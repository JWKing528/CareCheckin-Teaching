namespace CareCheckinApi.Models
{
    public class PunchRequest
    {
        public string ChRecNo { get; set; } = "";
        public DateTime DtStart { get; set; }     // 與排班列表回傳的 dtStart 原樣送回
        public string PunchType { get; set; } = "";   // I = 上班, O = 下班
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        // 注意：不再有 EmpNo。員工編號一律由後端從驗證後的身分取得，不信任前端
    }
}
