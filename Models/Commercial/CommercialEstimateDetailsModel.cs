using System;

namespace MISReports_Api.Models
{
    // Commercial Estimate Details - one row per estimate / PIV
    public class CommercialEstimateDetailsModel
    {
        public string ApplicationNo { get; set; }
        public string IdNo { get; set; }
        public string Name { get; set; }
        public string Address { get; set; }
        public string SchemeName { get; set; }
        public decimal? EstimateCost { get; set; }
        public string District { get; set; }
        public string Electorate { get; set; }
        public string AgaDivision { get; set; }
        public string GsDivision { get; set; }
        public string ServiceDepotName { get; set; }
        public string FundSource { get; set; }
        public string AllocatedTo { get; set; }
        public string EstimateCreated { get; set; }
        public string Description { get; set; }
        public string ApplicationStatus { get; set; }
        public DateTime? ApprovedDate { get; set; }
        public string AllocatedForConstruction { get; set; }
        public decimal? Contingency { get; set; }
        public string Demand { get; set; }
        public string PivNo { get; set; }
        public decimal? PivAmount { get; set; }
        public DateTime? PivDate { get; set; }
        public string ChequeNo { get; set; }
        public DateTime? PaidDate { get; set; }
        public string CctName { get; set; }
    }

    // Total row shown at the end of the report
    public class CommercialEstimateDetailsTotalsModel
    {
        // Counted once per application, so an estimate with several PIVs is not added twice
        public decimal EstimateCost { get; set; }
        public decimal Contingency { get; set; }
        public decimal PivAmount { get; set; }
        public int ApplicationCount { get; set; }
        public int RecordCount { get; set; }
    }
}
