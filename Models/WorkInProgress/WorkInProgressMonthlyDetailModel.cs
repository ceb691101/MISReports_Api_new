using System;

namespace MISReports_Api.Models
{
    // One row per document / project, with LAB / MAT / OTHER debit & credit pivoted.
    // Debit = ADD transactions, Credit = DED transactions.
    public class WorkInProgressMonthlyDetailModel
    {
        public int LogYear { get; set; }
        public int LogMonth { get; set; }
        public string DocNo { get; set; }
        public string ProjectNo { get; set; }
        public string FundSource { get; set; }
        public string DocProfile { get; set; }
        public DateTime? AcctDate { get; set; }
        public decimal LabDebit { get; set; }
        public decimal LabCredit { get; set; }
        public decimal MatDebit { get; set; }
        public decimal MatCredit { get; set; }
        public decimal OtherDebit { get; set; }
        public decimal OtherCredit { get; set; }
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public string CctName { get; set; }
    }

    // Grand total row shown at the end of the report
    public class WorkInProgressMonthlyDetailTotalsModel
    {
        public decimal LabDebit { get; set; }
        public decimal LabCredit { get; set; }
        public decimal MatDebit { get; set; }
        public decimal MatCredit { get; set; }
        public decimal OtherDebit { get; set; }
        public decimal OtherCredit { get; set; }
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
    }
}
