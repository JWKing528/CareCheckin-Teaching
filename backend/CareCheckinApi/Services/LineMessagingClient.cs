using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace CareCheckinApi.Services
{
    /// <summary>呼叫 LINE Messaging API 回覆訊息。Reply 不計入推播額度。</summary>
    public class LineMessagingClient
    {
        private readonly HttpClient _http;
        private readonly ILogger<LineMessagingClient> _log;

        public LineMessagingClient(HttpClient http, IConfiguration config, ILogger<LineMessagingClient> log)
        {
            _log = log;
            _http = http;
            _http.BaseAddress = new Uri("https://api.line.me/");
            _http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", config["Line:MessagingAccessToken"]);
        }

        /// <summary>用 replyToken 回覆文字（一次最多 5 則；replyToken 只能用一次、很快就失效）</summary>
        public async Task ReplyAsync(string replyToken, params string[] texts)
        {
            var payload = new
            {
                replyToken,
                messages = texts.Take(5).Select(t => new { type = "text", text = t })
            };

            var res = await _http.PostAsJsonAsync("v2/bot/message/reply", payload);
            if (!res.IsSuccessStatusCode)
                _log.LogWarning("LINE Reply 失敗 {Status}: {Body}", (int)res.StatusCode, await res.Content.ReadAsStringAsync());
        }
    }
}
