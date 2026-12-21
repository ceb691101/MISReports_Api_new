using System;

namespace MISReports_Api.Models.ConstructionNew
{
    public class InProgressJobsDetailModel
    {
        public string District { get; set; }
        public string ServiceDepoName { get; set; }
        public string Electorate { get; set; }
        public string ProjectNo { get; set; }
        public string FundId { get; set; }
        public string Decrp { get; set; }
        public decimal? Ht { get; set; }
        public decimal? Lt { get; set; }
        public string FileNo { get; set; }
        public decimal? Ss { get; set; }
        public string SupBy { get; set; }
        public string EstBy { get; set; }
        public decimal? CPercentage { get; set; }
        public DateTime? JobAssDate { get; set; }
        public decimal? StdCost { get; set; }
        public DateTime? TargetDate { get; set; }
        public string ConBy { get; set; }
        public string Remarks { get; set; }
        public string CctName { get; set; }
    }
}
