using System;
namespace MISReports_Api.Models.Accounts
{
    public class MaterialFlowProvStoresModel
    {
        public string MatCd { get; set; }
        public string TrxType { get; set; }
        public string DocNo { get; set; }
        public string DocPf { get; set; }
        public DateTime? TrxDate { get; set; }
        public string Ref1 { get; set; }
        public string Ref2 { get; set; }
        public string Ref3 { get; set; }
        public string Ref4 { get; set; }
        public string IsRef { get; set; }
        public string RefC6 { get; set; }
        public decimal? TrxQty { get; set; }
        public string CctName { get; set; }
    }
}
