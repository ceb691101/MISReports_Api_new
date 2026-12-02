using System;

namespace MISReports_Api.Models
{
    public class ProjectPaySlipDetailsModel
    {
        public string DocNo { get; set; }
        public DateTime? DocDt { get; set; }
        public string ProjectNo { get; set; }
        public string ResCd { get; set; }
        public decimal? TrxAmt { get; set; }
        public string Payee { get; set; }
        public string CctName { get; set; }
    }
}
