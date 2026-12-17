using MISReports_Api.Models.JobDetails;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Globalization;
using System.Threading.Tasks;

namespace MISReports_Api.DAL.JobDetails
{
    public class JobDetailsReportDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        public async Task<List<string>> GetFundIds()
        {
            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            const string sql = @"
                SELECT DISTINCT TRIM(fund_id) AS val
                  FROM pcesthmt
                 WHERE fund_id IS NOT NULL AND LOWER(TRIM(fund_id)) <> 'null'
                UNION
                SELECT DISTINCT TRIM(fund_id) AS val
                  FROM pcesthtt
                 WHERE fund_id IS NOT NULL AND LOWER(TRIM(fund_id)) <> 'null'
                 ORDER BY 1";

            return await FetchDistinctStringsAsync(sql, "GetFundIds");
        }

        public async Task<List<string>> GetCategoryCodes()
        {
            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            const string sql = @"
                SELECT DISTINCT TRIM(cat_cd) AS val
                  FROM pcesthmt
                 WHERE cat_cd IS NOT NULL AND LOWER(TRIM(cat_cd)) <> 'null'
                UNION
                SELECT DISTINCT TRIM(cat_cd) AS val
                  FROM pcesthtt
                 WHERE cat_cd IS NOT NULL AND LOWER(TRIM(cat_cd)) <> 'null'
                 ORDER BY 1";

            return await FetchDistinctStringsAsync(sql, "GetCategoryCodes");
        }

        private async Task<List<string>> FetchDistinctStringsAsync(string sql, string operationName)
        {
            var result = new List<string>();
            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandTimeout = 60;

                    await conn.OpenAsync();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            if (!reader.IsDBNull(0))
                            {
                                string val = reader.GetValue(0)?.ToString()?.Trim();
                                if (!string.IsNullOrEmpty(val))
                                    result.Add(val);
                            }
                        }
                    }
                }

                return result;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "{operationName} failed", operationName);
                throw new Exception($"Database operation failed: {ex.Message}", ex);
            }
        }

        public async Task<List<JobDetailsReportModel>> GetJobDetails(
            string costctr,
            DateTime fromDate,
            DateTime toDate,
            string fundId,
            string catCd)
        {
            if (string.IsNullOrWhiteSpace(costctr))
                throw new ArgumentException("Cost center is required.", nameof(costctr));

            if (toDate.Date < fromDate.Date)
                throw new ArgumentException("To date cannot be earlier than from date.", nameof(toDate));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            string trimmedCostCtr = costctr.Trim();
            string trimmedFundId = string.IsNullOrWhiteSpace(fundId) || fundId.Trim().Equals("ALL", StringComparison.OrdinalIgnoreCase)
                ? null
                : fundId.Trim();
            string trimmedCatCd = string.IsNullOrWhiteSpace(catCd) || catCd.Trim().Equals("ALL", StringComparison.OrdinalIgnoreCase)
                ? null
                : catCd.Trim();

            string formattedFromDate = fromDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            string formattedToDate = toDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);

            string fundFilter = trimmedFundId == null ? "1 = 1" : "TRIM(D.fund_id) = TRIM(:fundId)";
            string catFilter = trimmedCatCd == null ? "1 = 1" : "TRIM(D.cat_cd) = TRIM(:catCd)";

            string sql = $@"
                SELECT DISTINCT
                       D.estimate_no,
                       D.project_no,
                       D.fund_id,
                       D.cat_cd,
                       D.descr,
                       D.std_cost,
                       D.prj_ass_dt,
                       (SELECT MAX(allocated_to)
                          FROM spestedy_cons
                         WHERE TRIM(westimate_no) = TRIM(D.estimate_no)
                           AND status = 'E') AS ES,
                       (CASE WHEN D.status = 1  THEN 'Open'
                             WHEN D.status = 3  THEN 'Closed'
                             WHEN D.status = 6  THEN 'TO BE APPROVED (CONSTRUCTION REVISED JOBS)'
                             WHEN D.status IN (5, 7) THEN 'UNDER-REVISION'
                             WHEN D.status IN (4) THEN 'SOFT-CLOSE'
                             WHEN D.status IN (0) THEN 'CANCEL'
                             WHEN D.status = 19 THEN 'EXISTING JOB ENTRY'
                             WHEN D.status = 22 THEN 'TO BE ALLOCATED TO CONTRACTOR'
                             WHEN D.status IN (55, 56, 57, 58, 59, 61) THEN 'TO BE APPROVED (DEPOT REVISED JOBS)'
                             WHEN D.status IN (60) THEN 'REVISED JOB APPROVED.CONSUMER SHOULD BE PAY EXTRA AMOUNT'
                             ELSE 'UNKNOWN' END) AS status,
                       (SELECT MAX(dept_nm) FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS CCT_NAME
                  FROM pcesthmt D
                 WHERE TRIM(D.dept_id) = TRIM(:costctr)
                   AND D.prj_ass_dt >= TO_DATE(:fromDate, 'yyyy/mm/dd')
                   AND D.prj_ass_dt <= TO_DATE(:toDate, 'yyyy/mm/dd')
                   AND {fundFilter}
                   AND {catFilter}
                UNION ALL
                SELECT DISTINCT
                       D.estimate_no,
                       D.project_no,
                       D.fund_id,
                       D.cat_cd,
                       D.descr,
                       D.std_cost,
                       D.prj_ass_dt,
                       (SELECT MAX(allocated_to)
                          FROM spestedy_cons
                         WHERE TRIM(westimate_no) = TRIM(D.estimate_no)
                           AND status = 'E') AS ES,
                       (CASE WHEN D.status = 22 THEN 'Contractor allocated'
                             ELSE 'Ready to open job' END) AS status,
                       (SELECT MAX(dept_nm) FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS CCT_NAME
                  FROM pcesthtt D
                 WHERE TRIM(D.dept_id) = TRIM(:costctr)
                   AND D.prj_ass_dt >= TO_DATE(:fromDate, 'yyyy/mm/dd')
                   AND D.prj_ass_dt <= TO_DATE(:toDate, 'yyyy/mm/dd')
                   AND NOT EXISTS (
                         SELECT 1
                           FROM pcesthmt h
                          WHERE TRIM(h.estimate_no) = TRIM(D.estimate_no)
                   )
                   AND {fundFilter}
                   AND {catFilter}
                 ORDER BY 3, 1";

            var result = new List<JobDetailsReportModel>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.CommandTimeout = 180;
                    cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = trimmedCostCtr });
                    cmd.Parameters.Add(new OracleParameter("fromDate", OracleDbType.Varchar2) { Value = formattedFromDate });
                    cmd.Parameters.Add(new OracleParameter("toDate", OracleDbType.Varchar2) { Value = formattedToDate });
                    if (trimmedFundId != null)
                        cmd.Parameters.Add(new OracleParameter("fundId", OracleDbType.Varchar2) { Value = trimmedFundId });
                    if (trimmedCatCd != null)
                        cmd.Parameters.Add(new OracleParameter("catCd", OracleDbType.Varchar2) { Value = trimmedCatCd });

                    await conn.OpenAsync();

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            result.Add(new JobDetailsReportModel
                            {
                                EstimateNo = SafeGetString(reader, "estimate_no"),
                                ProjectNo = SafeGetString(reader, "project_no"),
                                FundId = SafeGetString(reader, "fund_id"),
                                CatCd = SafeGetString(reader, "cat_cd"),
                                Descr = SafeGetString(reader, "descr"),
                                StdCost = SafeGetDecimal(reader, "std_cost"),
                                PrjAssDt = SafeGetDate(reader, "prj_ass_dt"),
                                Es = SafeGetString(reader, "ES"),
                                Status = SafeGetString(reader, "status"),
                                CctName = SafeGetString(reader, "CCT_NAME")
                            });
                        }
                    }
                }

                return result;
            }
            catch (Exception ex)
            {
                logger.Error(
                    ex,
                    "GetJobDetails failed. costctr={costctr}, fromDate={fromDate}, toDate={toDate}, fundId={fundId}, catCd={catCd}",
                    trimmedCostCtr,
                    formattedFromDate,
                    formattedToDate,
                    trimmedFundId,
                    trimmedCatCd);
                throw new Exception($"Database operation failed: {ex.Message}", ex);
            }
        }

        private static string SafeGetString(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            return reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal)?.ToString()?.Trim();
        }

        private static DateTime? SafeGetDate(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            return reader.IsDBNull(ordinal) ? (DateTime?)null : Convert.ToDateTime(reader.GetValue(ordinal));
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
