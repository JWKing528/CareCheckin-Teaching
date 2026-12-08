namespace CareCheckinApi.Models
{
    public class ScheduleItem
    {
        public string? chRecNo { get; set; }
        public string? chCaseName { get; set; }
        public DateTime dtSchedule { get; set; }
        public DateTime dtStart { get; set; }
        public DateTime dtEnd { get; set; }
        public string? chServiceAddress { get; set; }
        public string? chServiceItems { get; set; }
        public DateTime? InTime { get; set; }
        public string? InStatus { get; set; }
        public DateTime? OutTime { get; set; }
        public string? OutStatus { get; set; }
    }
}
