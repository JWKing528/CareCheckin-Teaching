namespace CareCheckinApi.Models
{
    /// <summary>通過驗證後的居服員身分（由 LineAuthFilter 放進 HttpContext）</summary>
    public class EmpInfo
    {
        public string EmpNo { get; set; } = "";
        public string? EmpName { get; set; }
    }
}
