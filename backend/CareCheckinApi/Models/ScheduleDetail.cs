namespace CareCheckinApi.Models
{
    public class ScheduleDetail
    {
        public DateTime dtStart { get; set; }
        public DateTime dtEnd { get; set; }
        public decimal? decLatitude { get; set; }
        public decimal? decLongitude { get; set; }
    }
}
