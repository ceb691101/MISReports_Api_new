namespace MISReports_Api.Models
{
    // Cost Center Wise Bank Slip - one row per payment, in the bank's upload layout (columns A - L).
    // Every value is text so leading zeros are kept in the Excel file.
    public class CostCenterBankSlipModel
    {
        public string BankCode { get; set; }        // A  (4)
        public string BranchCode { get; set; }      // B  (3)
        public string Constant1 { get; set; }       // C  (3)  always "000"
        public string AccountNo { get; set; }       // D  (12)
        public string PayeeName { get; set; }       // E  (20)
        public string Constant2 { get; set; }       // F  (2)  always "23"
        public string Constant3 { get; set; }       // G  (1)  always "0"
        public string Amount { get; set; }          // H  (12) amount in cents
        public string ReferenceNo1 { get; set; }    // I  (15)
        public string ReferenceNo2 { get; set; }    // J  (15)
        public string Date { get; set; }            // K  (6)  YYMMDD
        public string Constant5 { get; set; }       // L  (6)  always "000000"
        public string PaySlipNo { get; set; }       // sort key only, not part of the bank file
        public string CctName { get; set; }
    }
}
