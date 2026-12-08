namespace CareCheckinApi.Helpers
{
    /// <summary>打卡狀態判定。刻意寫成「純函式」（沒有資料庫、沒有 DateTime.Now），方便單元測試。</summary>
    public static class PunchRules
    {
        /// <returns>Status: N=正常 L=遲到 E=早退；DiffMinutes: 與預定時間的差（正數=晚於預定）</returns>
        public static (string Status, int DiffMinutes) Judge(
            string punchType, DateTime now, DateTime schStart, DateTime schEnd,
            int lateGraceMinutes, int earlyOutGraceMinutes)
        {
            DateTime plan = punchType == "I" ? schStart : schEnd;
            int diff = (int)Math.Round((now - plan).TotalMinutes);

            string status = punchType == "I"
                ? (now > schStart.AddMinutes(lateGraceMinutes) ? "L" : "N")
                : (now < schEnd.AddMinutes(-earlyOutGraceMinutes) ? "E" : "N");

            return (status, diff);
        }
    }
}
