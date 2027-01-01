using System;

namespace MISReports_Api.Models
{
    public class ErrorIncbpmtett_sub_acc
    {
        public string DeptId { get; set; }
        public string GlCd { get; set; }
        public string SubAc { get; set; }
        public string DocNo { get; set; }
        public DateTime? DocDt { get; set; }
        public decimal? DrAmt { get; set; }
        public decimal? CrAmt { get; set; }
    }
}
