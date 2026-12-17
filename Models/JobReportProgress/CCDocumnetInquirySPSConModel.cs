namespace MISReports_Api.Models.JobReportProgress
{
    // Job Progress Reports \ CC DocumnetInquirySPS Con (RepIdNo 256, CCDOCUMNETINQUIRYSPSCON)
    public class CCDocumnetInquirySPSConModel
    {
        public int? Status { get; set; }
        public string FundId { get; set; }
        public string EstimateNo { get; set; }
        public string CatCd { get; set; }
        public decimal? WorkCost { get; set; }
        public decimal? StandardCost { get; set; }
        public string ProjectNo { get; set; }
        public string Descr { get; set; }
        public string TranStatus { get; set; }
        public string CctName { get; set; }
    }
}
