using System;
namespace MISReports_Api.Models.Accounts
{
    public class SystemAdminInquiryModel
    {
        public string FormatCd { get; set; }
        public int? OrdSieries { get; set; }
        public string FirstNo { get; set; }
        public int? NofDocs { get; set; }
        public string NextDocNo { get; set; }
        public string SubTitle { get; set; }
        public string ModiBy { get; set; }
        public DateTime? ModiDt { get; set; }
        public string Year { get; set; }
        public string CctName { get; set; }
        public string IncDocNo { get; set; }
        public string LastIncNo { get; set; }
        public int? Status { get; set; }
    }
}
