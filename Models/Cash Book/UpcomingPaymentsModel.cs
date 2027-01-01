using System;

namespace MISReports_Api.Models
{
    public class UpcomingPaymentsModel
    {
        public string DocNo { get; set; }
        public string Payee { get; set; }
        public string CurCd { get; set; }
        public decimal? NonTaxabl { get; set; }
        public decimal? InvAmt { get; set; }
        public DateTime? DueDt { get; set; }
        public string TranStatus { get; set; }
        public string DeptId { get; set; }
        public string Instance { get; set; }
        public DateTime? LastUpdateTime { get; set; }
        public string CctName { get; set; }
    }
}
