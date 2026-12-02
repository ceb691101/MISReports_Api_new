namespace MISReports_Api.Models
{
    // SMC estimate \ Job status inquiry - one row per estimate / status
    public class SMCEstimateJobStatusModel
    {
        public int Status { get; set; }
        public string TranStatus { get; set; }
        public string ApplicationSubType { get; set; }
        public string FundId { get; set; }
        public string ApplicationId { get; set; }
        public string EstimateNo { get; set; }
        public string ProjectNo { get; set; }
        public decimal? DetailCost { get; set; }
        public decimal? StandardCost { get; set; }
        public string Name { get; set; }
        public string Address { get; set; }
        public string CctName { get; set; }
    }
}
