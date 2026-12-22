namespace MISReports_Api.Models.ConstructionNew
{
    public class JobProgressWithinPeriodModel
    {
        public string FileNo { get; set; }
        public string ProjectNo { get; set; }
        public string FundId { get; set; }
        public string Decrp { get; set; }
        public string ConBy { get; set; }
        public string SupBy { get; set; }
        public decimal? CPercentage { get; set; }
        public string Remarks { get; set; }
        public string FileRef { get; set; }
        public decimal? StdCost { get; set; }
        public string SupEe { get; set; }
        public string CctName { get; set; }
    }
}
