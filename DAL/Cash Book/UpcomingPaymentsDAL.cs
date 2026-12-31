using MISReports_Api.Models;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Threading.Tasks;

namespace MISReports_Api.DAL
{
    public class UpcomingPaymentsDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        public async Task<List<UpcomingPaymentsModel>> GetReportAsync(string curDate)
        {
            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            const string query = @"
SELECT
    a.doc_no,
    (SELECT MAX(sup_nm) FROM cbsupm WHERE sup_cd = a.sup_cd AND status = 2 AND dept_id = a.dept_id) AS Payee,
    a.cur_cd,
    a.non_taxabl,
    a.inv_amt AS inv_amt,
    a.due_dt,
    (CASE
        WHEN a.status = 1 THEN 'New'
        WHEN a.status = 2 THEN '1st. Send for Approval'
        WHEN a.status = 3 THEN 'Approved'
        WHEN a.status = 4 THEN 'Rejected'
        WHEN a.status = 5 THEN 'Payment voucher generated'
        WHEN a.status = 6 THEN '2nd sent for approval'
        WHEN a.status = 7 THEN 'Approved once'
        WHEN a.status = 8 THEN 'Rejected once'
        WHEN a.status = 9 THEN 'Unpost cancel'
        WHEN a.status = 10 THEN 'Post Cancel'
        WHEN a.status = 0 THEN 'Transferred to main'
        ELSE NULL
    END) AS tran_status,
    a.dept_id,
    sys_context('USERENV', 'DB_UNIQUE_NAME') AS Instance,
    scn_to_timestamp(b.current_scn) AS Last_Update_Time,
    (SELECT MAX(dept_nm) FROM gldeptm WHERE dept_id = a.dept_id) AS CCT_NAME
FROM CBPINHTT a, dual, V$DATABASE b
WHERE a.due_dt >= TO_DATE(:curDate, 'yyyy/mm/dd')
ORDER BY a.doc_no";

            var result = new List<UpcomingPaymentsModel>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(query, conn))
                {
                    cmd.BindByName = true;
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandTimeout = 120;

                    cmd.Parameters.Add("curDate", OracleDbType.Varchar2).Value = curDate;

                    await conn.OpenAsync();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            result.Add(new UpcomingPaymentsModel
                            {
                                DocNo = GetString(reader, "doc_no"),
                                Payee = GetString(reader, "Payee"),
                                CurCd = GetString(reader, "cur_cd"),
                                NonTaxabl = GetNullableDecimal(reader, "non_taxabl"),
                                InvAmt = GetNullableDecimal(reader, "inv_amt"),
                                DueDt = GetNullableDateTime(reader, "due_dt"),
                                TranStatus = GetString(reader, "tran_status"),
                                DeptId = GetString(reader, "dept_id"),
                                Instance = GetString(reader, "Instance"),
                                LastUpdateTime = GetNullableDateTime(reader, "Last_Update_Time"),
                                CctName = GetString(reader, "CCT_NAME")
                            });
                        }
                    }
                }

                return result;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "UpcomingPaymentsDAL.GetReportAsync failed for curDate={CurDate}", curDate);
                throw new Exception($"Failed to retrieve Upcoming Payments Report: {ex.Message}", ex);
            }
        }

        private static string GetString(IDataRecord reader, string columnName)
        {
            int idx = reader.GetOrdinal(columnName);
            return reader.IsDBNull(idx) ? null : reader.GetValue(idx)?.ToString()?.Trim();
        }

        private static decimal? GetNullableDecimal(IDataRecord reader, string columnName)
        {
            int idx = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(idx)) return null;
            return Convert.ToDecimal(reader.GetValue(idx));
        }

        private static DateTime? GetNullableDateTime(IDataRecord reader, string columnName)
        {
            int idx = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(idx)) return null;
            return Convert.ToDateTime(reader.GetValue(idx));
        }
    }
}
