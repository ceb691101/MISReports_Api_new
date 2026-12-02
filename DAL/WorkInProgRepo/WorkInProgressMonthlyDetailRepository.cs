using System.Configuration;
using MISReports_Api.Models;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace MISReports_Api.DAL
{
    public class WorkInProgressMonthlyDetailRepository
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        // Work in Progress - Monthly Detail
        // Debit = ADD transactions, Credit = DED transactions, split by resource class LAB / MAT / OTHER.
        public async Task<List<WorkInProgressMonthlyDetailModel>> GetMonthlyDetail(
            string costctr, int repYear, int startMonth, int endMonth)
        {
            var list = new List<WorkInProgressMonthlyDetailModel>();
            costctr = costctr?.Trim();

            Debug.WriteLine($"GetMonthlyDetail started: costctr={costctr}, year={repYear}, months={startMonth}-{endMonth}");

            try
            {
                string connectionString = ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;
                if (string.IsNullOrEmpty(connectionString))
                    throw new Exception("Connection string HQOracle is null or empty");

                using (var conn = new OracleConnection(connectionString))
                {
                    await conn.OpenAsync();

                    string sql = @"
                        select x.log_yr,
                               x.log_mth,
                               x.doc_pf,
                               x.doc_no,
                               x.acct_dt,
                               x.project_no,
                               x.fund_source,
                               SUM(case when x.res_cls = 'LAB'   and x.add_ded = 'ADD' then x.trx_amt else 0 end) as lab_debit,
                               SUM(case when x.res_cls = 'LAB'   and x.add_ded = 'DED' then x.trx_amt else 0 end) as lab_credit,
                               SUM(case when x.res_cls = 'MAT'   and x.add_ded = 'ADD' then x.trx_amt else 0 end) as mat_debit,
                               SUM(case when x.res_cls = 'MAT'   and x.add_ded = 'DED' then x.trx_amt else 0 end) as mat_credit,
                               SUM(case when x.res_cls = 'OTHER' and x.add_ded = 'ADD' then x.trx_amt else 0 end) as oth_debit,
                               SUM(case when x.res_cls = 'OTHER' and x.add_ded = 'DED' then x.trx_amt else 0 end) as oth_credit,
                               SUM(case when x.add_ded = 'ADD' then x.trx_amt else 0 end) as total_debit,
                               SUM(case when x.add_ded = 'DED' then x.trx_amt else 0 end) as total_credit,
                               (select dept_nm from gldeptm where dept_id = :costctr) as cct_name
                          from (
                                select T2.log_yr,
                                       T2.log_mth,
                                       T2.doc_pf,
                                       T2.doc_no,
                                       T2.acct_dt,
                                       T3.project_no,
                                       T4.fund_source,
                                       trim(T3.add_ded) as add_ded,
                                       NVL(T3.trx_amt, 0) as trx_amt,
                                       (case when T1.res_type is null or T1.res_type like '%MAT%' then 'MAT'
                                             when T1.res_type like 'LABOUR%' then 'LAB'
                                             else 'OTHER' end) as res_cls
                                  from glvochmt T2,
                                       pcesthmt T4,
                                       (pctrxdmt T3 LEFT OUTER JOIN pcrsgrpm T1 on T3.res_cd = T1.res_cd)
                                 where T3.doc_no = T2.doc_no
                                   and T3.doc_pf = T2.doc_pf
                                   and T4.project_no = T3.project_no
                                   and T2.log_yr = :repyear
                                   and T2.log_mth >= :startmonth
                                   and T2.log_mth <= :endmonth
                                   and T2.dept_id = :costctr
                                   and T4.dept_id = :costctr
                                   and T4.cat_cd not in ('MTN','MAIN','MAINT','MTN_TL','MTN_TL_REH','BDJ','7840','LSF','MAINTENANCE','AMU','MNT','EMU','PSF','FSM','MDR')
                               ) x
                         group by x.log_yr, x.log_mth, x.project_no, x.fund_source, x.doc_no, x.doc_pf, x.acct_dt
                         order by x.project_no asc, x.fund_source asc, x.doc_no asc, x.doc_pf asc, x.acct_dt asc";

                    using (var cmd = new OracleCommand(sql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.CommandTimeout = 180; // 3 minutes timeout
                        cmd.Parameters.Add("costctr", OracleDbType.Varchar2).Value = costctr;
                        cmd.Parameters.Add("repyear", OracleDbType.Int32).Value = repYear;
                        cmd.Parameters.Add("startmonth", OracleDbType.Int32).Value = startMonth;
                        cmd.Parameters.Add("endmonth", OracleDbType.Int32).Value = endMonth;

                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            while (await reader.ReadAsync())
                            {
                                list.Add(new WorkInProgressMonthlyDetailModel
                                {
                                    LogYear = SafeGetInt(reader, "log_yr"),
                                    LogMonth = SafeGetInt(reader, "log_mth"),
                                    DocProfile = SafeGetString(reader, "doc_pf")?.Trim(),
                                    DocNo = SafeGetString(reader, "doc_no")?.Trim(),
                                    AcctDate = SafeGetDateTime(reader, "acct_dt"),
                                    ProjectNo = SafeGetString(reader, "project_no")?.Trim(),
                                    FundSource = SafeGetString(reader, "fund_source")?.Trim(),
                                    LabDebit = SafeGetDecimal(reader, "lab_debit"),
                                    LabCredit = SafeGetDecimal(reader, "lab_credit"),
                                    MatDebit = SafeGetDecimal(reader, "mat_debit"),
                                    MatCredit = SafeGetDecimal(reader, "mat_credit"),
                                    OtherDebit = SafeGetDecimal(reader, "oth_debit"),
                                    OtherCredit = SafeGetDecimal(reader, "oth_credit"),
                                    TotalDebit = SafeGetDecimal(reader, "total_debit"),
                                    TotalCredit = SafeGetDecimal(reader, "total_credit"),
                                    CctName = SafeGetString(reader, "cct_name")?.Trim()
                                });
                            }
                        }
                    }
                }

                Debug.WriteLine($"GetMonthlyDetail completed. Records: {list.Count}");
                return list;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetMonthlyDetail failed (exception rethrown). costctr={costctr}, year={repYear}, startMonth={startMonth}, endMonth={endMonth}",
                    costctr, repYear, startMonth, endMonth);
                throw new Exception($"Database operation failed: {ex.Message}", ex);
            }
        }

        // Grand totals for all debit / credit columns
        public WorkInProgressMonthlyDetailTotalsModel CalculateTotals(List<WorkInProgressMonthlyDetailModel> rows)
        {
            rows = rows ?? new List<WorkInProgressMonthlyDetailModel>();
            return new WorkInProgressMonthlyDetailTotalsModel
            {
                LabDebit = rows.Sum(r => r.LabDebit),
                LabCredit = rows.Sum(r => r.LabCredit),
                MatDebit = rows.Sum(r => r.MatDebit),
                MatCredit = rows.Sum(r => r.MatCredit),
                OtherDebit = rows.Sum(r => r.OtherDebit),
                OtherCredit = rows.Sum(r => r.OtherCredit),
                TotalDebit = rows.Sum(r => r.TotalDebit),
                TotalCredit = rows.Sum(r => r.TotalCredit)
            };
        }

        // Helper methods for safe data conversion
        private string SafeGetString(OracleDataReader reader, string columnName)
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

        private int SafeGetInt(OracleDataReader reader, string columnName)
        {
            try
            {
                int ordinal = reader.GetOrdinal(columnName);
                return reader.IsDBNull(ordinal) ? 0 : Convert.ToInt32(reader.GetValue(ordinal));
            }
            catch
            {
                return 0;
            }
        }

        private decimal SafeGetDecimal(OracleDataReader reader, string columnName)
        {
            try
            {
                int ordinal = reader.GetOrdinal(columnName);
                return reader.IsDBNull(ordinal) ? 0m : Convert.ToDecimal(reader.GetValue(ordinal));
            }
            catch
            {
                return 0m;
            }
        }

        private DateTime? SafeGetDateTime(OracleDataReader reader, string columnName)
        {
            try
            {
                int ordinal = reader.GetOrdinal(columnName);
                return reader.IsDBNull(ordinal) ? (DateTime?)null : reader.GetDateTime(ordinal);
            }
            catch
            {
                return null;
            }
        }
    }
}
