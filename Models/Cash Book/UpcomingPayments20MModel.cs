using System;
using System.Collections.Generic;

namespace MISReports_Api.Models
{
    public class UpcomingPayments20MItem
    {
        public string DocNo { get; set; }
        public string Payee { get; set; }
        public string CurCd { get; set; }
        public decimal? NonTaxabl { get; set; }
        public DateTime? DueDt { get; set; }
        public string TranStatus { get; set; }
        public decimal? InvAmt { get; set; }
        public string DeptId { get; set; }
        public string CctName { get; set; }
    }

    public class BusinessUnitExpenditureItem
    {
        public string CompNm { get; set; }
        public decimal Actual { get; set; }
        public decimal Forecast { get; set; }
        public decimal Variance { get; set; }
    }

    public class UpcomingPayments20MResponse
    {
        public List<UpcomingPayments20MItem> Rows { get; set; } = new List<UpcomingPayments20MItem>();
        public List<BusinessUnitExpenditureItem> BusinessUnitChart { get; set; } = new List<BusinessUnitExpenditureItem>();
    }
}
