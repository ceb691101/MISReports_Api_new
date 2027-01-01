using MISReports_Api.Models.WorkInProgress;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Globalization;
using System.Threading.Tasks;

namespace MISReports_Api.DAL.WorkInProgRepo
{
    public class WipSoftHardCloseCatCodeDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        private const string Sql = @"
            SELECT cat_cd,
                   SUM(HC_Jobs_C) AS HC_Jobs_C,
                   SUM(HC_Jobs) AS HC_Jobs,
                   SUM(SC_Jobs_C) AS SC_Jobs_C,
                   SUM(SC_Jobs) AS SC_Jobs,
                   MAX(cct_name) AS cct_name
              FROM (
                    SELECT T2.cat_cd,
                           COUNT(project_no) AS HC_Jobs_C,
                           NVL(SUM(T2.std_cost), 0) AS HC_Jobs,
                           0 AS SC_Jobs_C,
                           0 AS SC_Jobs,
                           (SELECT MAX(dept_nm) FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS cct_name
                      FROM pcesthmt T2
                     WHERE T2.status = 3
                       AND T2.conf_dt >= TO_DATE(:fromDate, 'yyyy/mm/dd')
                       AND T2.conf_dt <= TO_DATE(:toDate, 'yyyy/mm/dd')
                       AND TRIM(T2.dept_id) = TRIM(:costctr)
                     GROUP BY T2.cat_cd
                    UNION ALL
                    SELECT T2.cat_cd,
                           0 AS HC_Jobs_C,
                           0 AS HC_Jobs,
                           COUNT(project_no) AS SC_Jobs_C,
                           NVL(SUM(T2.std_cost), 0) AS SC_Jobs,
                           (SELECT MAX(dept_nm) FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS cct_name
                      FROM pcesthmt T2
                     WHERE T2.apr_dt1 >= TO_DATE(:fromDate, 'yyyy/mm/dd')
                       AND T2.apr_dt1 <= TO_DATE(:toDate, 'yyyy/mm/dd')
                       AND TRIM(T2.dept_id) = TRIM(:costctr)
                     GROUP BY T2.cat_cd
                   )
             GROUP BY cat_cd
             ORDER BY cat_cd";

        public async Task<List<WipSoftHardCloseCatCodeModel>> GetSummary(
            string costctr,
            DateTime fromDate,
            DateTime toDate)
        {
            if (string.IsNullOrWhiteSpace(costctr))
                throw new ArgumentException("Cost center is required.", nameof(costctr));

            if (toDate.Date < fromDate.Date)
                throw new ArgumentException("To date cannot be earlier than from date.", nameof(toDate));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            string formattedFromDate = fromDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            string formattedToDate = toDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            var list = new List<WipSoftHardCloseCatCodeModel>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(Sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.CommandTimeout = 180;
                    cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = costctr.Trim() });
                    cmd.Parameters.Add(new OracleParameter("fromDate", OracleDbType.Varchar2) { Value = formattedFromDate });
                    cmd.Parameters.Add(new OracleParameter("toDate", OracleDbType.Varchar2) { Value = formattedToDate });

                    await conn.OpenAsync();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            list.Add(new WipSoftHardCloseCatCodeModel
                            {
                                CatCd = SafeGetString(reader, "cat_cd"),
                                HcJobsC = SafeGetDecimal(reader, "HC_Jobs_C"),
                                HcJobs = SafeGetDecimal(reader, "HC_Jobs"),
                                ScJobsC = SafeGetDecimal(reader, "SC_Jobs_C"),
                                ScJobs = SafeGetDecimal(reader, "SC_Jobs"),
                                CctName = SafeGetString(reader, "cct_name")
                            });
                        }
                    }
                }

                return list;
            }
            catch (Exception ex)
            {
                logger.Error(
                    ex,
                    "GetSummary failed for costctr={costctr}, fromDate={fromDate}, toDate={toDate}",
                    costctr,
                    fromDate,
                    toDate);
                throw new Exception($"Database operation failed: {ex.Message}", ex);
            }
        }

        private static string SafeGetString(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;

            return reader.GetValue(ordinal)?.ToString()?.Trim();
        }

        private static decimal SafeGetDecimal(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return 0m;

            OracleDecimal od = reader.GetOracleDecimal(ordinal);
            try
            {
                od = OracleDecimal.SetPrecision(od, 28);
                return od.Value;
            }
            catch (OverflowException)
            {
                return (decimal)(double)od;
            }
        }
    }
}
