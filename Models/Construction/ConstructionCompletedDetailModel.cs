using System;

namespace MISReports_Api.Models.Accounts
{
    public class ConstructionCompletedDetailModel
    {
        public string District { get; set; }
        public string ServiceDepoName { get; set; }
        public string Electorate { get; set; }
        public string ProjectNo { get; set; }
        public string FundId { get; set; }
        public string FileNo { get; set; }
        public string Decrp { get; set; }
        public decimal? Ht33 { get; set; }
        public decimal? Ht11 { get; set; }
        public decimal? Lt3Phase { get; set; }
        public decimal? LtSPhase { get; set; }
        public decimal? Lt13 { get; set; }
        public decimal? Abc5W { get; set; }
        public decimal? Abc4W { get; set; }
        public decimal? AbcSecct { get; set; }
        public decimal? Sub33 { get; set; }
        public decimal? Sub11 { get; set; }
        public string ConBy { get; set; }
        public string SupBy { get; set; }
        public decimal? CPercentage { get; set; }
        public decimal? StdCost { get; set; }
        public string EstBy { get; set; }
        public DateTime? CompDate { get; set; }
        public string CctName { get; set; }
    }
}
