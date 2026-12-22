using MISReports_Api.Models.ConstructionNew;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Threading.Tasks;

namespace MISReports_Api.DAL.ConstructionNew
{
    public class SummaryInProgressFundWiseDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        // Summary of In Progress Construction Jobs (Fund wise).
        // Differences from the original Jasper SQL:
        //  - Grouped by fund and progress band only (not district), so "All District" gives one
        //    row per fund as in the printed report; totals are the same.
        //  - The unused "cwd" column is dropped (its MAX(B.cpercentage) nested inside SUM
        //    references the outer table and is not valid in Oracle).
        //  - An empty district gives LIKE '%%' (all districts), exactly as the original.
        private const string Sql = @"
            SELECT TRIM(A.fund_id) AS fund_id,
                   CASE WHEN B.cpercentage < 15 THEN 'Progress Below   15%'
                        WHEN B.cpercentage >= 15 AND B.cpercentage < 88 THEN 'Progress Between 15% and 88%'
                        ELSE 'Progress Over 88%' END AS c8,
                   COUNT(A.project_no) AS no_jobs,
                   SUM(C.std_cost) AS std_cost,
                   (SELECT MAX(dept_nm) FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS CCT_NAME
              FROM pcinitialdata A,
                   pcmilesumary B,
                   pcesthmt C
             WHERE A.dept_id = B.dept_id
               AND TRIM(A.file_no) = TRIM(B.project_no)
               AND TRIM(A.file_no) = TRIM(C.estimate_no)
               AND A.dept_id = C.dept_id
               AND TRIM(A.fund_id) = TRIM(C.fund_id)
               AND TRIM(A.dept_id) = TRIM(:costctr)
               AND TRIM(A.district) LIKE '%' || TRIM(:district) || '%'
               AND B.cpercentage <= 100
             GROUP BY TRIM(A.fund_id),
                      CASE WHEN B.cpercentage < 15 THEN 'Progress Below   15%'
                           WHEN B.cpercentage >= 15 AND B.cpercentage < 88 THEN 'Progress Between 15% and 88%'
                           ELSE 'Progress Over 88%' END
             ORDER BY 1, 2";

        public async Task<List<SummaryInProgressFundWiseModel>> GetSummary(string costctr, string district)
        {
            if (string.IsNullOrWhiteSpace(costctr))
                throw new ArgumentException("Cost center is required.", nameof(costctr));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            string trimmedCostCtr = costctr.Trim();
            string trimmedDistrict = string.IsNullOrWhiteSpace(district) ? null : district.Trim();
            var list = new List<SummaryInProgressFundWiseModel>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(Sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.CommandTimeout = 180;
                    cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = trimmedCostCtr });
                    cmd.Parameters.Add(new OracleParameter("district", OracleDbType.Varchar2)
                    {
                        Value = (object)trimmedDistrict ?? DBNull.Value
                    });

                    await conn.OpenAsync();

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            list.Add(new SummaryInProgressFundWiseModel
                            {
                                FundId = SafeGetString(reader, "fund_id"),
                                ProgressBand = SafeGetString(reader, "c8"),
                                NoJobs = (int)(SafeGetDecimal(reader, "no_jobs") ?? 0),
                                StdCost = SafeGetDecimal(reader, "std_cost"),
                                CctName = SafeGetString(reader, "CCT_NAME")
                            });
                        }
                    }
                }

                return list;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetSummary failed. costctr={costctr}, district={district}", trimmedCostCtr, trimmedDistrict);
                throw new Exception($"Database operation failed: {ex.Message}", ex);
            }
        }

        private static string SafeGetString(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            return reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal)?.ToString()?.Trim();
        }

        private static decimal? SafeGetDecimal(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal)) return null;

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
