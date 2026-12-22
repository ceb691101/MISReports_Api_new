using MISReports_Api.Models.ConstructionNew;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Globalization;
using System.Threading.Tasks;

namespace MISReports_Api.DAL.ConstructionNew
{
    public class JobProgressWithinPeriodDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        private static string NormalizeAllFilter(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Trim().Equals("ALL", StringComparison.OrdinalIgnoreCase))
                return null;
            return value.Trim();
        }

        public async Task<(List<string> FundIds, List<string> Contractors, List<string> EsList)> GetFilterOptions(string costctr)
        {
            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            string trimmedCostCtr = string.IsNullOrWhiteSpace(costctr) ? null : costctr.Trim();

            string fundSql = trimmedCostCtr == null
                ? @"SELECT DISTINCT TRIM(fund_id) AS val
                      FROM pcesthmt
                     WHERE fund_id IS NOT NULL AND LOWER(TRIM(fund_id)) <> 'null'
                    UNION
                    SELECT DISTINCT TRIM(fund_id) AS val
                      FROM pcesthtt
                     WHERE fund_id IS NOT NULL AND LOWER(TRIM(fund_id)) <> 'null'
                     ORDER BY 1"
                : @"SELECT DISTINCT TRIM(fund_id) AS val
                      FROM pcinitialdata
                     WHERE fund_id IS NOT NULL AND LOWER(TRIM(fund_id)) <> 'null'
                       AND TRIM(dept_id) = TRIM(:costctr)
                     ORDER BY 1";

            string contractorSql = @"
                SELECT DISTINCT TRIM(con_by) AS val
                  FROM pcinitialdata
                 WHERE con_by IS NOT NULL AND LOWER(TRIM(con_by)) <> 'null'
                   AND TRIM(dept_id) = TRIM(:costctr)
                 ORDER BY 1";

            string esSql = @"
                SELECT DISTINCT TRIM(sup_by) AS val
                  FROM pcinitialdata
                 WHERE sup_by IS NOT NULL AND LOWER(TRIM(sup_by)) <> 'null'
                   AND TRIM(dept_id) = TRIM(:costctr)
                 ORDER BY 1";

            var fundIds = await FetchDistinctValuesAsync(fundSql, trimmedCostCtr);
            var contractors = trimmedCostCtr == null
                ? new List<string>()
                : await FetchDistinctValuesAsync(contractorSql, trimmedCostCtr);
            var esList = trimmedCostCtr == null
                ? new List<string>()
                : await FetchDistinctValuesAsync(esSql, trimmedCostCtr);

            return (fundIds, contractors, esList);
        }

        private async Task<List<string>> FetchDistinctValuesAsync(string sql, string costctr)
        {
            var result = new List<string>();
            using (var conn = new OracleConnection(_connectionString))
            using (var cmd = new OracleCommand(sql, conn))
            {
                cmd.CommandType = CommandType.Text;
                cmd.BindByName = true;
                cmd.CommandTimeout = 60;
                if (costctr != null)
                {
                    cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = costctr });
                }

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

        private static string BuildSql(bool hasFundId, bool hasContractorId, bool hasEs)
        {
            string extraFilters = string.Empty;
            if (hasFundId) extraFilters += "\n               AND TRIM(A.fund_id) = TRIM(:fundId)";
            if (hasContractorId) extraFilters += "\n               AND TRIM(A.con_by) = TRIM(:contractorId)";
            if (hasEs) extraFilters += "\n               AND TRIM(A.sup_by) = TRIM(:es)";

            return $@"
            SELECT DISTINCT
                   A.file_no,
                   D.project_no,
                   TRIM(A.fund_id) AS fund_id,
                   A.decrp,
                   A.con_by,
                   A.sup_by,
                   B.cpercentage AS cpercentage,
                   B.remarks,
                   C.file_ref,
                   D.std_cost,
                   A.SUP_EE,
                   (SELECT MAX(dept_nm) FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS CCT_NAME
              FROM pcmiledates B,
                   pcinitialdata A,
                   estimate_referencebs C,
                   pcesthmt D
             WHERE A.dept_id = B.dept_id
               AND TRIM(A.file_no) = TRIM(B.project_no)
               AND A.file_no = C.westimate_no
               AND TRIM(A.dept_id) = TRIM(:costctr)
               AND B.cpercentage >= :fromNo
               AND B.cpercentage <= :toNo
               AND B.enter_date >= TO_DATE(:fromDate, 'yyyy/mm/dd')
               AND B.enter_date <= TO_DATE(:toDate, 'yyyy/mm/dd')
               AND TRIM(D.estimate_no) = TRIM(C.westimate_no)
               AND D.dept_id = C.dept_id{extraFilters}
             GROUP BY TRIM(A.fund_id),
                      A.con_by,
                      A.file_no,
                      D.project_no,
                      A.sup_by,
                      A.decrp,
                      B.cpercentage,
                      C.file_ref,
                      D.std_cost,
                      A.SUP_EE,
                      B.remarks
            UNION ALL
            SELECT DISTINCT
                   A.file_no,
                   D.project_no,
                   TRIM(A.fund_id) AS fund_id,
                   A.decrp,
                   A.con_by,
                   A.sup_by,
                   B.cpercentage AS cpercentage,
                   B.remarks,
                   C.file_ref,
                   D.std_cost,
                   A.SUP_EE,
                   (SELECT MAX(dept_nm) FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS CCT_NAME
              FROM pcmiledates B,
                   pcinitialdata A,
                   estimate_referencebs C,
                   pcesthtt D
             WHERE A.dept_id = B.dept_id
               AND TRIM(A.file_no) = TRIM(B.project_no)
               AND A.file_no = C.westimate_no
               AND TRIM(A.dept_id) = TRIM(:costctr)
               AND B.cpercentage >= :fromNo
               AND B.cpercentage <= :toNo
               AND B.enter_date >= TO_DATE(:fromDate, 'yyyy/mm/dd')
               AND B.enter_date <= TO_DATE(:toDate, 'yyyy/mm/dd')
               AND TRIM(D.estimate_no) = TRIM(C.westimate_no)
               AND D.dept_id = C.dept_id{extraFilters}
               AND NOT EXISTS (
                     SELECT 1
                       FROM pcesthmt h
                      WHERE TRIM(h.estimate_no) = TRIM(D.estimate_no)
               )
             GROUP BY TRIM(A.fund_id),
                      A.con_by,
                      A.file_no,
                      D.project_no,
                      A.sup_by,
                      A.decrp,
                      B.cpercentage,
                      B.project_no,
                      B.mile_id,
                      C.file_ref,
                      C.westimate_no,
                      C.dept_id,
                      D.std_cost,
                      A.SUP_EE,
                      B.remarks
             ORDER BY 2";
        }

        public async Task<List<JobProgressWithinPeriodModel>> GetJobProgressWithinPeriod(
            string costctr,
            DateTime fromDate,
            DateTime toDate,
            decimal fromNo,
            decimal toNo,
            string contractorId = null,
            string fundId = null,
            string es = null)
        {
            if (string.IsNullOrWhiteSpace(costctr))
                throw new ArgumentException("Cost center is required.", nameof(costctr));

            if (toDate.Date < fromDate.Date)
                throw new ArgumentException("To date cannot be earlier than from date.", nameof(toDate));

            if (toNo < fromNo)
                throw new ArgumentException("To No cannot be less than From No.", nameof(toNo));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            string trimmedCostCtr = costctr.Trim();
            string trimmedContractorId = NormalizeAllFilter(contractorId);
            string trimmedFundId = NormalizeAllFilter(fundId);
            string trimmedEs = NormalizeAllFilter(es);
            string formattedFromDate = fromDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            string formattedToDate = toDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            string sql = BuildSql(trimmedFundId != null, trimmedContractorId != null, trimmedEs != null);
            var list = new List<JobProgressWithinPeriodModel>();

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
                    cmd.Parameters.Add(new OracleParameter("fromNo", OracleDbType.Decimal) { Value = fromNo });
                    cmd.Parameters.Add(new OracleParameter("toNo", OracleDbType.Decimal) { Value = toNo });
                    if (trimmedFundId != null)
                        cmd.Parameters.Add(new OracleParameter("fundId", OracleDbType.Varchar2) { Value = trimmedFundId });
                    if (trimmedContractorId != null)
                        cmd.Parameters.Add(new OracleParameter("contractorId", OracleDbType.Varchar2) { Value = trimmedContractorId });
                    if (trimmedEs != null)
                        cmd.Parameters.Add(new OracleParameter("es", OracleDbType.Varchar2) { Value = trimmedEs });

                    await conn.OpenAsync();

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            list.Add(new JobProgressWithinPeriodModel
                            {
                                FileNo = SafeGetString(reader, "file_no"),
                                ProjectNo = SafeGetString(reader, "project_no"),
                                FundId = SafeGetString(reader, "fund_id"),
                                Decrp = SafeGetString(reader, "decrp"),
                                ConBy = SafeGetString(reader, "con_by"),
                                SupBy = SafeGetString(reader, "sup_by"),
                                CPercentage = SafeGetDecimal(reader, "cpercentage"),
                                Remarks = SafeGetString(reader, "remarks"),
                                FileRef = SafeGetString(reader, "file_ref"),
                                StdCost = SafeGetDecimal(reader, "std_cost"),
                                SupEe = SafeGetString(reader, "SUP_EE"),
                                CctName = SafeGetString(reader, "CCT_NAME")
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
                    "GetJobProgressWithinPeriod failed. costctr={costctr}, fromDate={fromDate}, toDate={toDate}, fromNo={fromNo}, toNo={toNo}",
                    trimmedCostCtr,
                    formattedFromDate,
                    formattedToDate,
                    fromNo,
                    toNo);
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
