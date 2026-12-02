using System;

namespace MISReports_Api.Models
{
    public class MaintenanceWorkInProgressModel
    {
        public string LogYr { get; set; }
        public string LogMth { get; set; }
        public string DocPf { get; set; }
        public string DocNo { get; set; }
        public DateTime? AcctDt { get; set; }
        public decimal? DedAmount { get; set; }
        public string ResType { get; set; }
        public decimal? AddAmount { get; set; }
        public string ProjectNo { get; set; }
        public string FundSource { get; set; }
        public string CctName { get; set; }
    }
}
