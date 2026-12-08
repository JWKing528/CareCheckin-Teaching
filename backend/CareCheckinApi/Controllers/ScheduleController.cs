using CareCheckinApi.Filters;
using CareCheckinApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace CareCheckinApi.Controllers
{
    [ApiController]
    [Route("api/schedule")]
    [ServiceFilter(typeof(LineAuthFilter))]
    public class ScheduleController : ControllerBase
    {
        private readonly ScheduleRepository _repo;
        public ScheduleController(ScheduleRepository repo) => _repo = repo;

        /// <summary>取得登入者「昨天～明天」的班表與打卡紀錄</summary>
        [HttpGet]
        public async Task<IActionResult> GetSchedule()
        {
            var empNo = HttpContext.GetEmp().EmpNo;   // 來自驗證結果，不是網址參數
            var today = DateTime.Today;
            var result = await _repo.GetAsync(empNo, today.AddDays(-1), today.AddDays(1));
            return Ok(result);
        }
    }
}
