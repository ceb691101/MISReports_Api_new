namespace MISReports_Api.Models.ConstructionNew
{
    public class SummaryInProgressFundWiseModel
    {
        public string FundId { get; set; }
        /// <summary>Progress band: "Progress Below   15%", "Progress Between 15% and 88%" or "Progress Over 88%".</summary>
        public string ProgressBand { get; set; }
        public int NoJobs { get; set; }
        public decimal? StdCost { get; set; }
        public string CctName { get; set; }
    }
}
