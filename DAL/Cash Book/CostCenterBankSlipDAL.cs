using System.Configuration;
using MISReports_Api.Models;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace MISReports_Api.DAL
{
    // Cost Center Wise Bank Slip
    public class CostCenterBankSlipDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private const string Sql = @"
            select distinct
                   substr(T3.sup_cls, 0, 4)    as sup_cls1,
                   substr(T3.sup_cls, 6, 3)    as sup_cls2,
                   '000'                       as con1,
                   substr(T3.addrs_4, 0, 12)   as acc_no,
                   substr(T3.sup_nm, 0, 20)    as payee,
                   '23'                        as con2,
                   '0'                         as con3,
                   T1.tot_pbl_sup * 100        as tot_pbl_sup,
                   substr(T1.doc_no, 15, 4)    as pay_slp_no,
                   substr(T1.ref_1, 1, 15)     as ref1,
                   substr(T1.ref_2, 1, 15)     as ref2,
                   to_char(T1.doc_dt, 'YYMMDD') as con4,
                   '000000'                    as con5,
                   (select dept_nm from gldeptm where dept_id = :costctr) as cct_name
              from cbpmthmt T1, cbsupm T3, cbpinhmt T2
             where T1.dept_id = :costctr
               and T1.dept_id = T3.dept_id
               and T3.sup_cd = T2.sup_cd
               and T2.doc_no = T1.pin_docno
               and T3.sup_cd not in ('SHROFF')
               and T1.doc_dt >= :fromDate
               and T1.doc_dt <= :toDate
             order by 9";

        public async Task<List<CostCenterBankSlipModel>> GetBankSlips(string costctr, DateTime fromDate, DateTime toDate)
        {
            var list = new List<CostCenterBankSlipModel>();
            costctr = costctr?.Trim();

            Debug.WriteLine($"GetBankSlips started: costctr={costctr}, from={fromDate:yyyy/MM/dd}, to={toDate:yyyy/MM/dd}");

            try
            {
                string connectionString = ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;
                if (string.IsNullOrEmpty(connectionString))
                    throw new Exception("Connection string HQOracle is null or empty");

                using (var conn = new OracleConnection(connectionString))
                {
                    await conn.OpenAsync();

                    using (var cmd = new OracleCommand(Sql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.CommandTimeout = 180; // 3 minutes timeout
                        cmd.Parameters.Add("costctr", OracleDbType.Varchar2).Value = costctr;
                        cmd.Parameters.Add("fromDate", OracleDbType.Date).Value = fromDate.Date;
                        cmd.Parameters.Add("toDate", OracleDbType.Date).Value = toDate.Date;

                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            while (await reader.ReadAsync())
                            {
                                // Each value is cut to the field length the bank file allows
                                list.Add(new CostCenterBankSlipModel
                                {
                                    BankCode = Fit(SafeGetString(reader, "sup_cls1"), 4),
                                    BranchCode = Fit(SafeGetString(reader, "sup_cls2"), 3),
                                    Constant1 = Fit(SafeGetString(reader, "con1"), 3),
                                    AccountNo = Fit(SafeGetString(reader, "acc_no"), 12),
                                    PayeeName = Fit(SafeGetString(reader, "payee"), 20),
                                    Constant2 = Fit(SafeGetString(reader, "con2"), 2),
                                    Constant3 = Fit(SafeGetString(reader, "con3"), 1),
                                    Amount = Fit(FormatAmount(reader, "tot_pbl_sup"), 12),
                                    ReferenceNo1 = Fit(SafeGetString(reader, "ref1"), 15),
                                    ReferenceNo2 = Fit(SafeGetString(reader, "ref2"), 15),
                                    Date = Fit(SafeGetString(reader, "con4"), 6),
                                    Constant5 = Fit(SafeGetString(reader, "con5"), 6),
                                    PaySlipNo = SafeGetString(reader, "pay_slp_no")?.Trim(),
                                    CctName = SafeGetString(reader, "cct_name")?.Trim()
                                });
                            }
                        }
                    }
                }

                Debug.WriteLine($"GetBankSlips completed. Records: {list.Count}");
                return list;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetBankSlips failed (exception rethrown). costctr={costctr}, fromDate={fromDate}, toDate={toDate}",
                    costctr, fromDate, toDate);
                throw new Exception($"Database operation failed: {ex.Message}", ex);
            }
        }

        // Trim and cut to the bank file's maximum field length
        private static string Fit(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            value = value.Trim();
            return value.Length > maxLength ? value.Substring(0, maxLength) : value;
        }

        // Amount is sent in cents as a whole number with no separators, e.g. 59085.30 -> "5908530"
        private static string FormatAmount(OracleDataReader reader, string columnName)
        {
            try
            {
                int ordinal = reader.GetOrdinal(columnName);
                if (reader.IsDBNull(ordinal)) return "0";
                var value = Convert.ToDecimal(reader.GetValue(ordinal));
                return Math.Round(value, 0, MidpointRounding.AwayFromZero)
                    .ToString("0", System.Globalization.CultureInfo.InvariantCulture);
            }
            catch
            {
                return "0";
            }
        }

        private static string SafeGetString(OracleDataReader reader, string columnName)
        {
            try
            {
                int ordinal = reader.GetOrdinal(columnName);
                return reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal).ToString();
            }
            catch
            {
                return null;
            }
        }
    }
}
