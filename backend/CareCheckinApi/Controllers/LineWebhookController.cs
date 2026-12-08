using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CareCheckinApi.Models;
using CareCheckinApi.Services;
using Dapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace CareCheckinApi.Controllers
{
    /// <summary>
    /// LINE Webhook
    /// </summary>
    [ApiController]
    [Route("api/line")]
    public class LineWebhookController : ControllerBase
    {
        private readonly string _connStr;
        private readonly string _channelSecret;
        private readonly LineMessagingClient _line;
        private readonly ScheduleRepository _schedule;
        private readonly ILogger<LineWebhookController> _log;

        public LineWebhookController(IConfiguration config, LineMessagingClient line,
            ScheduleRepository schedule, ILogger<LineWebhookController> log)
        {
            _connStr = config.GetConnectionString("Conn_BAMBOO")!;
            _channelSecret = config["Line:MessagingChannelSecret"] ?? "";
            _line = line;
            _schedule = schedule;
            _log = log;
        }

        [HttpPost("webhook")]
        public async Task<IActionResult> Webhook()
        {
            // 簽章要用「原始 body 字串」計算，所以不能用 [FromBody] 先反序列化
            using var reader = new StreamReader(Request.Body, Encoding.UTF8);
            var body = await reader.ReadToEndAsync();

            if (!IsValidSignature(body, Request.Headers["X-Line-Signature"].ToString()))
                return Unauthorized();

            using var doc = JsonDocument.Parse(body);
            foreach (var ev in doc.RootElement.GetProperty("events").EnumerateArray())
            {
                try { await HandleEventAsync(ev); }
                catch (Exception ex) { _log.LogError(ex, "處理 LINE 事件失敗"); }   // 單一事件失敗不影響其他事件
            }

            return Ok();   // 要盡快回 200，否則 LINE 會視為失敗
        }

        private bool IsValidSignature(string body, string signature)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_channelSecret));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(body));
            try { return CryptographicOperations.FixedTimeEquals(hash, Convert.FromBase64String(signature)); }
            catch (FormatException) { return false; }
        }

        private async Task HandleEventAsync(JsonElement ev)
        {
            if (!ev.TryGetProperty("replyToken", out var rt) || rt.GetString() is not { } replyToken) return;
            if (!ev.TryGetProperty("source", out var src) || !src.TryGetProperty("userId", out var uid)) return;
            var userId = uid.GetString()!;

            // 把三種事件統一成「指令字串」，後面用同一套邏輯處理
            string command = ev.GetProperty("type").GetString() switch
            {
                "follow" => "follow",
                "message" when ev.GetProperty("message").GetProperty("type").GetString() == "text"
                    => ev.GetProperty("message").GetProperty("text").GetString()?.Trim() ?? "",
                "postback" => ev.GetProperty("postback").GetProperty("data").GetString() ?? "",
                _ => ""
            };

            switch (command)
            {
                case "follow":
                    await EnsureLineUserAsync(userId);          // ← 新增
                    await _line.ReplyAsync(replyToken,
                        "歡迎使用居服員打卡服務！\n\n請將下一則訊息的代碼提供給管理員，完成綁定後即可使用選單打卡。",
                        userId);
                    break;

                case "綁定":
                    await EnsureLineUserAsync(userId);
                    await HandleBindAsync(replyToken, userId);
                    break;

                case "今日紀錄":
                case "action=today":
                    await HandleTodayAsync(replyToken, userId);
                    break;

                default:
                    await _line.ReplyAsync(replyToken, "可使用的指令：\n・綁定\n・今日紀錄\n或點下方選單「簽到退」打卡。");
                    break;
            }
        }

        private async Task EnsureLineUserAsync(string userId)
        {
            using var conn = new SqlConnection(_connStr);
            await conn.ExecuteAsync(@"
            IF NOT EXISTS (SELECT 1 FROM Care_LineBind WHERE chLineUserId = @userId)
            INSERT INTO Care_LineBind (chLineUserId) VALUES (@userId)",
                new { userId });
        }

        private async Task HandleBindAsync(string replyToken, string userId)
        {
            var emp = await GetBoundEmpAsync(userId);
            if (emp != null)
            {
                await _line.ReplyAsync(replyToken, $"您已綁定員工編號 {emp.EmpNo}（{emp.EmpName}），不需要再綁定。");
                return;
            }

            // 兩則訊息：說明 + 單獨一行代碼（方便長按複製）
            await _line.ReplyAsync(replyToken,
                "這是您的 LINE 代碼，請提供給管理員完成綁定：",
                userId);
        }

        private async Task HandleTodayAsync(string replyToken, string userId)
        {
            var emp = await GetBoundEmpAsync(userId);
            if (emp == null)
            {
                await _line.ReplyAsync(replyToken, "您尚未綁定員工帳號，請先輸入「綁定」取得代碼並提供給管理員。");
                return;
            }

            var today = DateTime.Today;
            var items = (await _schedule.GetAsync(emp.EmpNo, today, today)).ToList();
            await _line.ReplyAsync(replyToken, FormatToday(emp, items));
        }

        private async Task<EmpInfo?> GetBoundEmpAsync(string userId)
        {
            using var conn = new SqlConnection(_connStr);
            return await conn.QueryFirstOrDefaultAsync<EmpInfo>(
                "SELECT chEmpNo AS EmpNo, chEmpName AS EmpName FROM Care_LineBind WHERE chLineUserId = @userId AND chEmpNo IS NOT NULL",
                new { userId });
        }

        private static string FormatToday(EmpInfo emp, List<ScheduleItem> items)
        {
            if (items.Count == 0) return $"{emp.EmpName}，今天沒有排班。";

            var sb = new StringBuilder();
            sb.AppendLine($"📋 {DateTime.Today:MM/dd} 今日紀錄（{emp.EmpName}）");
            foreach (var s in items)
            {
                sb.AppendLine();
                sb.AppendLine($"{s.dtStart:HH:mm}-{s.dtEnd:HH:mm}  {s.chCaseName}");
                sb.AppendLine($"　上班：{FormatPunch(s.InTime, s.InStatus)}");
                sb.AppendLine($"　下班：{FormatPunch(s.OutTime, s.OutStatus)}");
            }
            return sb.ToString().TrimEnd();
        }

        private static string FormatPunch(DateTime? time, string? status)
        {
            if (time == null) return "未打卡";
            var label = status switch { "L" => "（遲到）", "E" => "（早退）", _ => "" };
            return $"{time:HH:mm}{label}";
        }
    }
}
