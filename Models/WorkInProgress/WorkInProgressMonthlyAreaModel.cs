using System;

namespace MISReports_Api.Models
{
    public class WorkInProgressMonthlyAreaModel
    {
        public string LogYr { get; set; }
        public string LogMth { get; set; }
        public string DeptId { get; set; }
        public string ProjectNo { get; set; }
        public string CatCd { get; set; }
        public string DocPf { get; set; }
        public string DocNo { get; set; }
        public DateTime? AcctDt { get; set; }
        public decimal? DedAmount { get; set; }   // Credit
        public string ResType { get; set; }       // MAT / LAB / OTHER
        public decimal? AddAmount { get; set; }   // Debit
        public string CctName { get; set; }       // Company (region) name
    }
}
