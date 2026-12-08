using CareCheckinApi.Filters;
using CareCheckinApi.Helpers;
using CareCheckinApi.Models;
using Dapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace CareCheckinApi.Controllers
{
    [ApiController]
    [Route("api/punch")]
    [ServiceFilter(typeof(LineAuthFilter))]
    public class PunchController : ControllerBase
    {
        private readonly string _connStr;
        private readonly IConfiguration _config;

        public PunchController(IConfiguration config)
        {
            _config = config;
            _connStr = config.GetConnectionString("Conn_BAMBOO")!;
        }

        /// <summary>
        /// 打卡規則：
        ///  - 上班(I)：每班只能一次，可提早 EarlyInMinutes 分鐘，班結束後不可打
        ///  - 下班(O)：可多次，每次都新增一筆（稽核軌跡），畫面以最新一筆為準
        ///  - 異常（遲到／早退）只標記狀態，不阻擋、不需填原因
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> Punch([FromBody] PunchRequest req)
        {
            var empNo = HttpContext.GetEmp().EmpNo;

            int earlyIn = _config.GetValue("PunchSettings:EarlyInMinutes", 10);
            int lateGrace = _config.GetValue("PunchSettings:LateGraceMinutes", 0);
            int earlyGrace = _config.GetValue("PunchSettings:EarlyOutGraceMinutes", 0);
            int maxDist = _config.GetValue("PunchSettings:MaxDistanceMeters", 30);

            if (req.PunchType != "I" && req.PunchType != "O")
                return BadRequest(new { message = "打卡類型錯誤" });

            using var conn = new SqlConnection(_connStr);

            // 1. 重新從 View 讀這一班（時間與座標都以資料庫為準，不信任前端；且只能查到自己的班）
            var s = await conn.QueryFirstOrDefaultAsync<ScheduleDetail>(@"
                SELECT dtStart, dtEnd, decLatitude, decLongitude FROM vw_Care_Schedule
                WHERE chEmpNo = @EmpNo AND chRecNo = @ChRecNo AND dtStart = @DtStart",
                new { EmpNo = empNo, req.ChRecNo, req.DtStart });

            if (s == null) return BadRequest(new { message = "查無此排班（可能已被調整，請重新整理）" });
            if (s.decLatitude == null || s.decLongitude == null)
                return BadRequest(new { message = "此個案尚未設定座標，請聯繫管理人員" });

            DateTime now = DateTime.Now;

            // 2. 時間視窗（只限制上班卡）
            if (req.PunchType == "I")
            {
                if (now < s.dtStart.AddMinutes(-earlyIn))
                    return BadRequest(new { message = $"太早了，{s.dtStart.AddMinutes(-earlyIn):HH:mm} 起才能上班打卡" });
                if (now > s.dtEnd)
                    return BadRequest(new { message = "已超過本班結束時間，無法打上班卡，請聯絡主管補登" });
            }

            // 3. GPS
            double distance = GeoHelper.GetDistanceMeters(req.Latitude, req.Longitude,
                (double)s.decLatitude.Value, (double)s.decLongitude.Value);
            if (distance > maxDist)
                return BadRequest(new { message = $"距離案家 {distance:F0} 公尺，超過允許範圍（{maxDist} 公尺）" });

            // 4. 重複與順序
            var done = (await conn.QueryAsync<string>(@"
                SELECT chPunchType FROM Care_Punch
                WHERE chRecNo = @ChRecNo AND chEmpNo = @EmpNo AND dtSchStart = @DtStart",
                new { req.ChRecNo, EmpNo = empNo, req.DtStart })).ToList();

            if (req.PunchType == "I" && done.Contains("I"))
                return BadRequest(new { message = "此班已打過上班卡" });
            if (req.PunchType == "I" && done.Contains("O"))
                return BadRequest(new { message = "此班已有下班紀錄，無法再補打上班卡，請聯絡主管補登" });
            if (req.PunchType == "O" && now < s.dtStart.AddMinutes(-earlyIn))
                return BadRequest(new { message = "尚未到服務時間，無法打下班卡" });
            //if (req.PunchType == "O" && !done.Contains("I"))
            //    return BadRequest(new { message = "請先完成上班打卡" });

            // 5. 判定狀態（只標記，不擋）
            var (status, diff) = PunchRules.Judge(req.PunchType, now, s.dtStart, s.dtEnd, lateGrace, earlyGrace);

            // 6. 寫入（時間用同一個 now，確保「判斷時」與「存檔時」一致）
            try
            {
                await conn.ExecuteAsync(@"
                    INSERT INTO Care_Punch (chRecNo, chEmpNo, dtSchStart, dtSchEnd, chPunchType, dtPunchTime,
                                            decLatitude, decLongitude, decDistance, intDiffMinutes, chStatus)
                    VALUES (@ChRecNo, @EmpNo, @DtStart, @DtEnd, @PunchType, @Now,
                            @Latitude, @Longitude, @Distance, @Diff, @Status)",
                    new
                    {
                        req.ChRecNo,
                        EmpNo = empNo,
                        req.DtStart,
                        DtEnd = s.dtEnd,
                        req.PunchType,
                        Now = now,
                        req.Latitude,
                        req.Longitude,
                        Distance = distance,
                        Diff = diff,
                        Status = status
                    });
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                // 連按兩次「上班打卡」時，第 4 步的檢查可能都通過；最後由資料庫的唯一索引擋下
                return BadRequest(new { message = "此班已打過上班卡" });
            }

            string label = status switch { "L" => "（遲到）", "E" => "（早退）", _ => "" };
            return Ok(new { message = $"打卡成功{label}", distance = Math.Round(distance, 1), status });
        }
    }
}
