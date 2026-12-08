using CareCheckinApi.Models;
using CareCheckinApi.Services;
using Dapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.SqlClient;

namespace CareCheckinApi.Filters
{
    /// <summary>
    /// 驗證流程：
    ///   Authorization: Bearer {LIFF idToken} → 呼叫 LINE verify 取得 userId → 查 Care_LineBind 得到員工編號
    /// 通過後，員工資料放在 HttpContext.Items["Emp"]，控制器用 HttpContext.GetEmp() 取得。
    /// </summary>
    public class LineAuthFilter : IAsyncAuthorizationFilter
    {
        private readonly LineAuthService _line;
        private readonly IConfiguration _config;
        private readonly string _connStr;

        public LineAuthFilter(LineAuthService line, IConfiguration config)
        {
            _line = line;
            _config = config;
            _connStr = config.GetConnectionString("Conn_BAMBOO")!;
        }

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var http = context.HttpContext;
            var header = http.Request.Headers.Authorization.ToString();

            // (1) 有帶 idToken → 走正式流程
            if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                var identity = await _line.VerifyIdTokenAsync(header["Bearer ".Length..].Trim());
                if (identity == null)
                {
                    context.Result = new UnauthorizedObjectResult(new { message = "登入已失效，請重新開啟頁面" });
                    return;
                }

                using var conn = new SqlConnection(_connStr);
                var emp = await conn.QueryFirstOrDefaultAsync<EmpInfo>(
                    @"SELECT chEmpNo AS EmpNo, chEmpName AS EmpName
                      FROM Care_LineBind WHERE chLineUserId = @userId  AND chEmpNo IS NOT NULL",
                    new { userId = identity.UserId });

                if (emp == null)
                {
                    context.Result = new ObjectResult(new
                    {
                        code = "NOT_BOUND",
                        message = "尚未綁定員工帳號，請把下方代碼提供給管理員",
                        lineUserId = identity.UserId
                    })
                    { StatusCode = StatusCodes.Status403Forbidden };
                    return;
                }

                http.Items["Emp"] = emp;
                return;
            }

            // (2) 沒帶 token，但開啟了開發模式 → 使用假身分（僅供本機開發 / 教學）
            if (_config.GetValue<bool>("Auth:DevMode"))
            {
                http.Items["Emp"] = new EmpInfo
                {
                    EmpNo = _config["Auth:DevEmpNo"] ?? "066001",
                    EmpName = "開發測試帳號"
                };
                return;
            }

            // (3) 其他一律拒絕
            context.Result = new UnauthorizedObjectResult(new { message = "請先登入" });
        }
    }

    public static class HttpContextEmpExtensions
    {
        public static EmpInfo GetEmp(this HttpContext http) => (EmpInfo)http.Items["Emp"]!;
    }
}
