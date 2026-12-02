using System;
using System.Collections.Generic;

namespace MISReports_Api.Models.CustomerDetails
{
    public class BillSmsInquiryRequest
    {
        public string AcctNumber { get; set; }
    }

    public class DelayInterestMessageItem
    {
        public string FName { get; set; }
        public string LName { get; set; }
        public string Address1 { get; set; }
        public string Address2 { get; set; }
        public string Address3 { get; set; }
        public string BillCycle { get; set; }
        public string CrntRdDate { get; set; }
        public string LstRdDate { get; set; }
        public double MnthBill { get; set; }
        public string SurchgDate { get; set; }
        public double PrnOutstand { get; set; }
        public string LasPymntDate { get; set; }
        public double LasPymntAmt { get; set; }
        public double LastBill { get; set; }
        public double BillSettle { get; set; }
        public double CrAfter30 { get; set; }
        public double CrAfterLastBill { get; set; }
        public double SurchgAmt { get; set; }
        public double SurchgBal { get; set; }
        public float IntRate { get; set; }
        public string Msg { get; set; }
        public bool IsValid { get; set; }
        public string Ex { get; set; }
    }

    public class DisconnectionNoticeItem
    {
        public string FName { get; set; }
        public string LName { get; set; }
        public string Address1 { get; set; }
        public string Address2 { get; set; }
        public string Address3 { get; set; }
        public string BillCycle { get; set; }
        public double MnthBill { get; set; }
        public double LastBill { get; set; }
        public float IntRate { get; set; }
        public double DtCrsum { get; set; }
        public double CrAftBil { get; set; }
        public double PrnOutstand { get; set; }
        public double NoticeBal { get; set; }
        public double CrntBalance { get; set; }
        public string Msg { get; set; }
        public string ProcessDate { get; set; }
        public string OrderTime { get; set; }
        public string AreaName { get; set; }
        public string TeleNo { get; set; }
        public string DailyPackNo { get; set; }
        public string ReaderCode { get; set; }
        public bool IsValid { get; set; }
        public string Ex { get; set; }
    }

    public class PaymentReminderItem
    {
        public string FName { get; set; }
        public string LName { get; set; }
        public string Address1 { get; set; }
        public string Address2 { get; set; }
        public string Address3 { get; set; }
        public string BillCycle { get; set; }
        public string SmsDate { get; set; }
        public string CrntRdDt { get; set; }
        public double CrntBalance { get; set; }
        public double SmsBill { get; set; }
        public double DrSum { get; set; }
        public double CrSum { get; set; }
        public double MonthBill { get; set; }
        public string SmsMsg { get; set; }
    }

    public class BillSmsInquiryResponse
    {
        public string AcctNumber { get; set; }
        public string AreaCode { get; set; }
        public string AreaName { get; set; }
        public string ProvinceName { get; set; }
        public string ProvinceServer { get; set; }
        public string CustomerName { get; set; }
        public string Address { get; set; }
        public string DailyPackNo { get; set; }
        public string ReaderCode { get; set; }
        public List<DelayInterestMessageItem> DelayInterestMessages { get; set; } = new List<DelayInterestMessageItem>();
        public List<DisconnectionNoticeItem> DisconnectionNotices { get; set; } = new List<DisconnectionNoticeItem>();
        public List<PaymentReminderItem> PaymentReminders { get; set; } = new List<PaymentReminderItem>();
        public string ErrorMessage { get; set; }
    }
}
