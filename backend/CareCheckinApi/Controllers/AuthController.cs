using CareCheckinApi.Filters;
using Microsoft.AspNetCore.Mvc;

namespace CareCheckinApi.Controllers
{
    [ApiController]
    [Route("api/auth")]
    [ServiceFilter(typeof(LineAuthFilter))]
    public class AuthController : ControllerBase
    {
        /// <summary>取得目前登入者的員工資料（前端用它確認身分）</summary>
        [HttpGet("me")]
        public IActionResult Me()
        {
            var emp = HttpContext.GetEmp();
            return Ok(new { empNo = emp.EmpNo, empName = emp.EmpName });
        }
    }
}
