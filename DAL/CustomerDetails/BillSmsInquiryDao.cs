using MISReports_Api.DBAccess;
using MISReports_Api.Models.CustomerDetails;
using NLog;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.OleDb;

namespace MISReports_Api.DAL.CustomerDetails
{
    public class BillSmsInquiryDao
    {
        private static readonly Logger logger = LogManager.GetCurrentClassLogger();
        private const string BillsmryConnectionName = "InformixConnection";

        private OleDbConnection GetBillsmryConnection()
        {
            var setting = ConfigurationManager.ConnectionStrings[BillsmryConnectionName];
            if (setting == null || string.IsNullOrWhiteSpace(setting.ConnectionString))
            {
                throw new Exception("Connection string 'InformixConnection' not found in configuration.");
            }
            return new OleDbConnection(setting.ConnectionString);
        }

        public BillSmsInquiryResponse GetBillSmsInquiry(string acctNumber)
        {
            var response = new BillSmsInquiryResponse
            {
                AcctNumber = acctNumber?.Trim()
            };

            if (string.IsNullOrWhiteSpace(response.AcctNumber))
            {
                response.ErrorMessage = "Account number is required.";
                return response;
            }

            try
            {
                using (var conn = GetBillsmryConnection())
                {
                    conn.Open();

                    // Step 1: Find Area Code from cust_hq in billsmrydb
                    string areaCode = "";
                    const string sqlCustHq = "SELECT area_code FROM cust_hq WHERE acct_number = ?";
                    using (var cmd = new OleDbCommand(sqlCustHq, conn))
                    {
                        cmd.Parameters.AddWithValue("?", response.AcctNumber);
                        using (var r = cmd.ExecuteReader())
                        {
                            if (r != null && r.Read())
                            {
                                areaCode = r["area_code"] != DBNull.Value ? r["area_code"].ToString().Trim() : "";
                            }
                        }
                    }

                    if (string.IsNullOrEmpty(areaCode))
                    {
                        response.ErrorMessage = $"Invalid Account Number. Customer account '{response.AcctNumber}' not found.";
                        return response;
                    }
                    response.AreaCode = areaCode;

                    // Step 2: Find Server, Area Name, and Province Name from prov_servers & areas
                    const string sqlServer = "SELECT p.prov_b_svr, a.area_name, p.prov_name FROM areas a, prov_servers p WHERE a.area_code = ? AND a.prov_code = p.prov_code";
                    using (var cmd = new OleDbCommand(sqlServer, conn))
                    {
                        cmd.Parameters.AddWithValue("?", areaCode);
                        using (var r = cmd.ExecuteReader())
                        {
                            if (r != null && r.Read())
                            {
                                response.ProvinceServer = r[0] != DBNull.Value ? r[0].ToString().Trim() : "";
                                response.AreaName = r[1] != DBNull.Value ? r[1].ToString().Trim() : "";
                                response.ProvinceName = r[2] != DBNull.Value ? r[2].ToString().Trim() : "";
                            }
                        }
                    }

                    if (string.IsNullOrEmpty(response.ProvinceServer))
                    {
                        response.ErrorMessage = $"Could not resolve province billing server for area code '{areaCode}'.";
                        return response;
                    }

                    string pSvr = response.ProvinceServer.Trim();

                    // Step 3.0: Retrieve Customer Name and Address from Province customers table
                    try
                    {
                        string sqlCust = $"SELECT cust_fname, cust_lname, address_1, address_2, address_3 FROM billing@{pSvr}:customers WHERE acct_number = ?";
                        using (var cmd = new OleDbCommand(sqlCust, conn))
                        {
                            cmd.Parameters.AddWithValue("?", response.AcctNumber);
                            using (var r = cmd.ExecuteReader())
                            {
                                if (r != null && r.Read())
                                {
                                    string fname = r["cust_fname"] != DBNull.Value ? r["cust_fname"].ToString().Trim() : "";
                                    string lname = r["cust_lname"] != DBNull.Value ? r["cust_lname"].ToString().Trim() : "";
                                    response.CustomerName = $"{fname} {lname}".Trim();

                                    string a1 = r["address_1"] != DBNull.Value ? r["address_1"].ToString().Trim() : "";
                                    string a2 = r["address_2"] != DBNull.Value ? r["address_2"].ToString().Trim() : "";
                                    string a3 = r["address_3"] != DBNull.Value ? r["address_3"].ToString().Trim() : "";
                                    response.Address = $"{a1}, {a2}, {a3}".Trim().TrimEnd(',');
                                }
                            }
                        }
                    }
                    catch (Exception exCust)
                    {
                        logger.Warn(exCust, "Could not fetch customers info for {0}", response.AcctNumber);
                    }

                    // Step 3.1: Delay Interest Messages
                    string sqlDely = $@"SELECT d.*, c.cust_fname, c.cust_lname, c.address_1, c.address_2, c.address_3 
                                        FROM billing@{pSvr}:delyint d, billing@{pSvr}:customers c 
                                        WHERE d.acct_number = ? AND c.acct_number = d.acct_number 
                                        ORDER BY d.bill_cycle";
                    try
                    {
                        using (var cmd = new OleDbCommand(sqlDely, conn))
                        {
                            cmd.Parameters.AddWithValue("?", response.AcctNumber);
                            using (var r = cmd.ExecuteReader())
                            {
                                while (r != null && r.Read())
                                {
                                    var item = new DelayInterestMessageItem
                                    {
                                        FName = r["cust_fname"]?.ToString()?.Trim() ?? "",
                                        LName = r["cust_lname"]?.ToString()?.Trim() ?? "",
                                        Address1 = r["address_1"]?.ToString()?.Trim() ?? "",
                                        Address2 = r["address_2"]?.ToString()?.Trim() ?? "",
                                        Address3 = r["address_3"]?.ToString()?.Trim() ?? "",
                                        BillCycle = r["bill_cycle"]?.ToString()?.Trim() ?? "",
                                        CrntRdDate = r["crnt_rd_dt"]?.ToString()?.Trim() ?? "",
                                        LstRdDate = r["last_rd_dt"]?.ToString()?.Trim() ?? "",
                                        MnthBill = SafeDouble(r["mnth_bill"]),
                                        SurchgDate = r["srchg_date"]?.ToString()?.Trim() ?? "",
                                        PrnOutstand = SafeDouble(r["prn_outstd"]),
                                        LasPymntDate = r["lst_pmnt_date"]?.ToString()?.Trim() ?? "",
                                        LasPymntAmt = SafeDouble(r["lst_pmnt_amt"]),
                                        LastBill = SafeDouble(r["last_bill"]),
                                        BillSettle = SafeDouble(r["bil_setl"]),
                                        CrAfter30 = SafeDouble(r["cr_aft30"]),
                                        CrAfterLastBill = SafeDouble(r["cr_af_bil"]),
                                        SurchgAmt = SafeDouble(r["srchg_amt"]),
                                        SurchgBal = SafeDouble(r["srchg_bal"]),
                                        IntRate = SafeFloat(r["int_rate"]),
                                        IsValid = true
                                    };

                                    string mssg = r["sms_msg"]?.ToString() ?? "";
                                    string teleNo = r["tele_no"]?.ToString()?.Trim() ?? "";
                                    if (string.IsNullOrWhiteSpace(mssg))
                                    {
                                        item.Msg = "";
                                    }
                                    else
                                    {
                                        item.Msg = teleNo + " --> " + mssg.Replace("%", " ");
                                    }

                                    response.DelayInterestMessages.Add(item);
                                }
                            }
                        }
                    }
                    catch (Exception exDely)
                    {
                        logger.Warn(exDely, "Error fetching DelayInterestMessages for account {0}", response.AcctNumber);
                    }

                    // Step 3.2: Disconnection Notices
                    string sqlNotices = $@"SELECT d.*, c.cust_fname, c.cust_lname, c.address_1, c.address_2, c.address_3, a.area_name 
                                           FROM billing@{pSvr}:defintdetl d, billing@{pSvr}:customers c, areas a 
                                           WHERE d.acct_number = ? AND c.acct_number = d.acct_number AND d.area_code = a.area_code 
                                           ORDER BY d.bill_cycle";
                    try
                    {
                        using (var cmd = new OleDbCommand(sqlNotices, conn))
                        {
                            cmd.Parameters.AddWithValue("?", response.AcctNumber);
                            using (var r = cmd.ExecuteReader())
                            {
                                while (r != null && r.Read())
                                {
                                    var item = new DisconnectionNoticeItem
                                    {
                                        FName = r["cust_fname"]?.ToString()?.Trim() ?? "",
                                        LName = r["cust_lname"]?.ToString()?.Trim() ?? "",
                                        Address1 = r["address_1"]?.ToString()?.Trim() ?? "",
                                        Address2 = r["address_2"]?.ToString()?.Trim() ?? "",
                                        Address3 = r["address_3"]?.ToString()?.Trim() ?? "",
                                        BillCycle = r["bill_cycle"]?.ToString()?.Trim() ?? "",
                                        MnthBill = SafeDouble(r["mnth_bill"]),
                                        LastBill = SafeDouble(r["last_bill"]),
                                        IntRate = SafeFloat(r["int_rate"]),
                                        DtCrsum = SafeDouble(r["dt_crsum"]),
                                        CrAftBil = SafeDouble(r["cr_af_bil"]),
                                        PrnOutstand = SafeDouble(r["prn_outstd"]),
                                        NoticeBal = SafeDouble(r["notice_bal"]),
                                        CrntBalance = SafeDouble(r["crnt_balance"]),
                                        ProcessDate = SafeColumnString(r, "srchnots_date"),
                                        OrderTime = SafeColumnString(r, "order_time"),
                                        AreaName = r["area_name"]?.ToString()?.Trim() ?? response.AreaName,
                                        TeleNo = r["tele_no"]?.ToString()?.Trim() ?? "",
                                        IsValid = true
                                    };

                                    string mssg = r["sms_msg"]?.ToString() ?? "";
                                    item.Msg = mssg.Replace("%", " ");

                                    response.DisconnectionNotices.Add(item);
                                }
                            }
                        }
                    }
                    catch (Exception exNotices)
                    {
                        logger.Warn(exNotices, "Error fetching DisconnectionNotices for account {0}", response.AcctNumber);
                    }

                    // Step 3.3: Lookup electric_{areaCode} for Daily Pack & Reader Code
                    if (!string.IsNullOrEmpty(areaCode))
                    {
                        try
                        {
                            string sqlElectric = $"SELECT dly_pack_no, reader_code FROM billing@{pSvr}:electric_{areaCode} WHERE acct_number = ?";
                            using (var cmd = new OleDbCommand(sqlElectric, conn))
                            {
                                cmd.Parameters.AddWithValue("?", response.AcctNumber);
                                using (var r = cmd.ExecuteReader())
                                {
                                    if (r != null && r.Read())
                                    {
                                        string dailyPk = r["dly_pack_no"]?.ToString()?.Trim() ?? "";
                                        string readerCd = r["reader_code"]?.ToString()?.Trim() ?? "";
                                        response.DailyPackNo = dailyPk;
                                        response.ReaderCode = readerCd;
                                        foreach (var notice in response.DisconnectionNotices)
                                        {
                                            notice.DailyPackNo = dailyPk;
                                            notice.ReaderCode = readerCd;
                                        }
                                    }
                                }
                            }
                        }
                        catch (Exception exElec)
                        {
                            logger.Warn(exElec, "Error fetching electric_{0} for account {1}", areaCode, response.AcctNumber);
                        }
                    }

                    // Step 3.4: Payment Reminders
                    string sqlReminders = $@"SELECT p.*, c.cust_fname, c.cust_lname, c.address_1, c.address_2, c.address_3 
                                             FROM billing@{pSvr}:pmnt_remind p, billing@{pSvr}:customers c 
                                             WHERE p.acct_number = ? AND c.acct_number = p.acct_number 
                                             ORDER BY p.bill_cycle";
                    try
                    {
                        using (var cmd = new OleDbCommand(sqlReminders, conn))
                        {
                            cmd.Parameters.AddWithValue("?", response.AcctNumber);
                            using (var r = cmd.ExecuteReader())
                            {
                                while (r != null && r.Read())
                                {
                                    var item = new PaymentReminderItem
                                    {
                                        FName = r["cust_fname"]?.ToString()?.Trim() ?? "",
                                        LName = r["cust_lname"]?.ToString()?.Trim() ?? "",
                                        Address1 = r["address_1"]?.ToString()?.Trim() ?? "",
                                        Address2 = r["address_2"]?.ToString()?.Trim() ?? "",
                                        Address3 = r["address_3"]?.ToString()?.Trim() ?? "",
                                        BillCycle = r["bill_cycle"]?.ToString()?.Trim() ?? "",
                                        SmsDate = SafeColumnString(r, "sms_date"),
                                        CrntRdDt = r["crnt_rd_dt"]?.ToString()?.Trim() ?? "",
                                        CrntBalance = SafeDouble(r["crnt_balance"]),
                                        SmsBill = SafeDouble(r["sms_bill"]),
                                        DrSum = SafeDouble(r["dr_sum"]),
                                        CrSum = SafeDouble(r["cr_sum"]),
                                        MonthBill = SafeDouble(r["month_bill"]),
                                    };

                                    string mssg = SafeColumnString(r, "sms_msg");
                                    string telNo = SafeColumnString(r, "tele_no");
                                    if (string.IsNullOrWhiteSpace(telNo)) telNo = SafeColumnString(r, "tel_no");
                                    if (string.IsNullOrWhiteSpace(mssg))
                                    {
                                        item.SmsMsg = "";
                                    }
                                    else
                                    {
                                        item.SmsMsg = telNo + " --> " + mssg.Replace("%", " ");
                                    }

                                    response.PaymentReminders.Add(item);
                                }
                            }
                        }
                    }
                    catch (Exception exRem)
                    {
                        logger.Warn(exRem, "Error fetching PaymentReminders for account {0}", response.AcctNumber);
                    }
                }
            }
            catch (Exception ex)
            {
                logger.Error(ex, "Error processing BillSmsInquiry for account {0}", acctNumber);
                response.ErrorMessage = ex.Message;
            }

            return response;
        }

        private static double SafeDouble(object value)
        {
            if (value == null || value == DBNull.Value) return 0.0;
            if (double.TryParse(value.ToString(), out double d)) return d;
            return 0.0;
        }

        private static float SafeFloat(object value)
        {
            if (value == null || value == DBNull.Value) return 0f;
            if (float.TryParse(value.ToString(), out float f)) return f;
            return 0f;
        }

        private static string SafeColumnString(OleDbDataReader r, string colName)
        {
            try
            {
                int ord = r.GetOrdinal(colName);
                if (ord >= 0 && !r.IsDBNull(ord)) return r.GetValue(ord)?.ToString()?.Trim();
            }
            catch { }
            return "";
        }
    }
}
