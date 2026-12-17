using System;

namespace MISReports_Api.Models.JobDetails
{
    public class JobDetailsReportModel
    {
        public string EstimateNo { get; set; }
        public string ProjectNo { get; set; }
        public string FundId { get; set; }
        public string CatCd { get; set; }
        public string Descr { get; set; }
        public decimal? StdCost { get; set; }
        public DateTime? PrjAssDt { get; set; }
        public string Es { get; set; }
        public string Status { get; set; }
        public string CctName { get; set; }
    }
}
