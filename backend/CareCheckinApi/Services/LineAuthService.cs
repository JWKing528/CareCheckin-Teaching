using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace CareCheckinApi.Services
{
    public record LineIdentity(string UserId, string? Name);

    /// <summary>呼叫 LINE 的 verify API，驗證 LIFF 的 idToken 並取得 LINE userId。</summary>
    public class LineAuthService
    {
        private readonly HttpClient _http;
        private readonly IMemoryCache _cache;
        private readonly string _channelId;

        public LineAuthService(HttpClient http, IMemoryCache cache, IConfiguration config)
        {
            _http = http;
            _cache = cache;
            _channelId = config["Line:LoginChannelId"] ?? "";
        }

        public async Task<LineIdentity?> VerifyIdTokenAsync(string idToken)
        {
            // 同一個 token 短時間內不重複打 LINE（每次 API 呼叫都驗證會很慢）
            if (_cache.TryGetValue(idToken, out LineIdentity? cached)) return cached;

            var res = await _http.PostAsync("https://api.line.me/oauth2/v2.1/verify",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["id_token"] = idToken,
                    ["client_id"] = _channelId
                }));

            if (!res.IsSuccessStatusCode) return null;   // 過期、偽造、channelId 不符，一律視為無效

            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            var root = doc.RootElement;

            var identity = new LineIdentity(
                root.GetProperty("sub").GetString()!,
                root.TryGetProperty("name", out var n) ? n.GetString() : null);

            // 快取到 token 到期前，最多 5 分鐘
            var ttl = TimeSpan.FromMinutes(5);
            if (root.TryGetProperty("exp", out var exp))
            {
                var left = DateTimeOffset.FromUnixTimeSeconds(exp.GetInt64()) - DateTimeOffset.UtcNow;
                if (left < ttl) ttl = left;
            }
            if (ttl > TimeSpan.Zero) _cache.Set(idToken, identity, ttl);

            return identity;
        }
    }
}
