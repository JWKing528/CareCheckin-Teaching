using CareCheckinApi.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace CareCheckinApi.Services
{
    /// <summary>班表 + 打卡紀錄查詢。ScheduleController 與 LINE Webhook 共用，避免 SQL 寫兩份。</summary>
    public class ScheduleRepository
    {
        private readonly string _connStr;
        public ScheduleRepository(IConfiguration config)
            => _connStr = config.GetConnectionString("Conn_BAMBOO")!;

        public async Task<IEnumerable<ScheduleItem>> GetAsync(string empNo, DateTime from, DateTime to)
        {
            using var conn = new SqlConnection(_connStr);

            // 簽到取「最早一筆」，簽退取「最新一筆」。
            // 用 OUTER APPLY + TOP 1，每班只會出一列；若用 LEFT JOIN，簽退多次就會把班表乘開成多列。
            const string sql = @"
SELECT s.chRecNo, s.chCaseName, s.dtSchedule, s.dtStart, s.dtEnd,
       s.chServiceAddress, s.chServiceItems,
       pIn.dtPunchTime  AS InTime,  pIn.chStatus  AS InStatus,
       pOut.dtPunchTime AS OutTime, pOut.chStatus AS OutStatus
FROM vw_Care_Schedule s
OUTER APPLY (
    SELECT TOP 1 p.dtPunchTime, p.chStatus
    FROM Care_Punch p
    WHERE p.chRecNo = s.chRecNo AND p.chEmpNo = s.chEmpNo
      AND p.dtSchStart = s.dtStart AND p.chPunchType = 'I'
    ORDER BY p.dtPunchTime ASC
) pIn
OUTER APPLY (
    SELECT TOP 1 p.dtPunchTime, p.chStatus
    FROM Care_Punch p
    WHERE p.chRecNo = s.chRecNo AND p.chEmpNo = s.chEmpNo
      AND p.dtSchStart = s.dtStart AND p.chPunchType = 'O'
    ORDER BY p.dtPunchTime DESC
) pOut
WHERE s.chEmpNo = @empNo
  AND s.chDate BETWEEN dbo.DateToC7(@from) AND dbo.DateToC7(@to)
ORDER BY s.dtStart";

            return await conn.QueryAsync<ScheduleItem>(sql, new { empNo, from, to });
        }
    }
}
