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
    public class InProgressJobsDetailDAL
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
                : @"SELECT DISTINCT TRIM(A.fund_id) AS val
                      FROM pcmilesumary B, pcinitialdata A
                     WHERE TRIM(A.dept_id) = TRIM(B.dept_id)
                       AND TRIM(A.file_no) = TRIM(B.project_no)
                       AND B.cpercentage < 88
                       AND TRIM(A.dept_id) = TRIM(:costctr)
                       AND A.fund_id IS NOT NULL AND LOWER(TRIM(A.fund_id)) <> 'null'
                     ORDER BY 1";

            string contractorSql = @"
                SELECT DISTINCT TRIM(A.con_by) AS val
                  FROM pcmilesumary B, pcinitialdata A
                 WHERE TRIM(A.dept_id) = TRIM(B.dept_id)
                   AND TRIM(A.file_no) = TRIM(B.project_no)
                   AND B.cpercentage < 88
                   AND TRIM(A.dept_id) = TRIM(:costctr)
                   AND A.con_by IS NOT NULL AND LOWER(TRIM(A.con_by)) <> 'null'
                 ORDER BY 1";

            string esSql = @"
                SELECT DISTINCT TRIM(A.sup_by) AS val
                  FROM pcmilesumary B, pcinitialdata A
                 WHERE TRIM(A.dept_id) = TRIM(B.dept_id)
                   AND TRIM(A.file_no) = TRIM(B.project_no)
                   AND B.cpercentage < 88
                   AND TRIM(A.dept_id) = TRIM(:costctr)
                   AND A.sup_by IS NOT NULL AND LOWER(TRIM(A.sup_by)) <> 'null'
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

        private static string BuildReportSql(
            bool hasFundId,
            bool hasContractor,
            bool hasEs,
            bool hasDistrict,
            bool hasCsc)
        {
            string extraFilters = string.Empty;
            if (hasFundId) extraFilters += "\n               AND TRIM(A.fund_id) LIKE '%' || TRIM(:fundId) || '%'";
            if (hasContractor) extraFilters += "\n               AND TRIM(A.con_by) LIKE '%' || TRIM(:contractor) || '%'";
            if (hasEs) extraFilters += "\n               AND TRIM(A.sup_by) LIKE '%' || TRIM(:es) || '%'";
            if (hasDistrict) extraFilters += "\n               AND TRIM(A.district) LIKE '%' || TRIM(:district) || '%'";
            if (hasCsc) extraFilters += "\n               AND TRIM(A.servicedeponame) LIKE '%' || TRIM(:csc) || '%'";

            return $@"
            SELECT DISTINCT
                   A.district,
                   A.servicedeponame,
                   A.electorate,
                   A.project_no,
                   A.fund_id,
                   A.decrp,
                   (CASE
                        WHEN A.HT_33 IS NULL THEN A.LT_11
                        WHEN A.LT_11 IS NULL THEN A.HT_33
                        ELSE SUM(A.HT_33 + A.LT_11)
                    END) AS HT,
                   SUM(A.LT3_Phase + A.LTS_Phase + A.LT1_3 + A.ABC5W + A.ABC4W + A.ABCSECCT) AS LT,
                   SUBSTR(A.file_no, 8, 12) AS file_no,
                   SUM(A.sub_33 + A.sub_11) AS ss,
                   A.sup_by,
                   A.est_by,
                   (B.cpercentage / 100) AS cpercentage,
                   A.Job_ass_date,
                   C.std_cost,
                   A.target_date,
                   A.con_by,
                   d.remarks,
                   (SELECT MAX(dept_nm) FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS CCT_NAME
              FROM pcmilesumary B,
                   pcmiledates d,
                   pcinitialdata A
                   LEFT OUTER JOIN pcesthmt C
                     ON TRIM(A.file_no) = TRIM(C.estimate_no)
                    AND C.dept_id = A.dept_id
             WHERE TRIM(A.dept_id) = TRIM(B.dept_id)
               AND TRIM(A.file_no) = TRIM(B.project_no)
               AND TRIM(A.file_no) = TRIM(d.project_no)
               AND TRIM(B.cpercentage) = (
                     SELECT DISTINCT TRIM(d1.cpercentage)
                       FROM pcmiledates d1
                      WHERE TRIM(d1.project_no) = TRIM(B.project_no)
                        AND TRIM(d1.dept_id) = TRIM(B.dept_id)
                        AND TRIM(d1.cpercentage) = TRIM(B.cpercentage)
               )
               AND (
                     SELECT MAX(d1.enter_date)
                       FROM pcmiledates d1
                      WHERE TRIM(d1.project_no) = TRIM(B.project_no)
                        AND TRIM(d1.dept_id) = TRIM(B.dept_id)
                        AND TRIM(d1.cpercentage) = TRIM(B.cpercentage)
               ) = d.enter_date
               AND TRIM(B.dept_id) = TRIM(d.dept_id)
               AND TRIM(B.project_no) = TRIM(d.project_no)
               AND B.cpercentage < 88
               AND TRIM(A.dept_id) = TRIM(:costctr){extraFilters}
             GROUP BY A.district,
                      A.servicedeponame,
                      A.electorate,
                      A.fund_id,
                      A.con_by,
                      A.sup_by,
                      A.project_no,
                      A.file_no,
                      A.Job_ass_date,
                      A.decrp,
                      C.std_cost,
                      B.cpercentage,
                      A.target_date,
                      d.remarks,
                      SUBSTR(A.file_no, 8, 12),
                      A.HT_33,
                      A.LT_11,
                      A.LT3_Phase,
                      A.LTS_Phase,
                      A.LT1_3,
                      A.ABC5W,
                      A.ABC4W,
                      A.ABCSECCT,
                      A.AUG_SUB,
                      A.sub_33,
                      A.est_by
             ORDER BY SUBSTR(A.file_no, 8, 12),
                      A.district,
                      A.servicedeponame,
                      A.electorate,
                      A.fund_id,
                      A.con_by,
                      A.sup_by,
                      A.project_no,
                      A.est_by";
        }

        public async Task<List<InProgressJobsDetailModel>> GetInProgressJobsDetail(
            string costctr,
            string fundId = null,
            string contractor = null,
            string es = null,
            string district = null,
            string csc = null)
        {
            if (string.IsNullOrWhiteSpace(costctr))
                throw new ArgumentException("Cost center is required.", nameof(costctr));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            string trimmedCostCtr = costctr.Trim();
            string trimmedFundId = NormalizeAllFilter(fundId);
            string trimmedContractor = NormalizeAllFilter(contractor);
            string trimmedEs = NormalizeAllFilter(es);
            string trimmedDistrict = NormalizeAllFilter(district);
            string trimmedCsc = NormalizeAllFilter(csc);

            string sql = BuildReportSql(
                trimmedFundId != null,
                trimmedContractor != null,
                trimmedEs != null,
                trimmedDistrict != null,
                trimmedCsc != null);

            var list = new List<InProgressJobsDetailModel>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.CommandTimeout = 180;
                    cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = trimmedCostCtr });
                    if (trimmedFundId != null)
                        cmd.Parameters.Add(new OracleParameter("fundId", OracleDbType.Varchar2) { Value = trimmedFundId });
                    if (trimmedContractor != null)
                        cmd.Parameters.Add(new OracleParameter("contractor", OracleDbType.Varchar2) { Value = trimmedContractor });
                    if (trimmedEs != null)
                        cmd.Parameters.Add(new OracleParameter("es", OracleDbType.Varchar2) { Value = trimmedEs });
                    if (trimmedDistrict != null)
                        cmd.Parameters.Add(new OracleParameter("district", OracleDbType.Varchar2) { Value = trimmedDistrict });
                    if (trimmedCsc != null)
                        cmd.Parameters.Add(new OracleParameter("csc", OracleDbType.Varchar2) { Value = trimmedCsc });

                    await conn.OpenAsync();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            list.Add(new InProgressJobsDetailModel
                            {
                                District = SafeGetString(reader, "district"),
                                ServiceDepoName = SafeGetString(reader, "servicedeponame"),
                                Electorate = SafeGetString(reader, "electorate"),
                                ProjectNo = SafeGetString(reader, "project_no"),
                                FundId = SafeGetString(reader, "fund_id"),
                                Decrp = SafeGetString(reader, "decrp"),
                                Ht = SafeGetDecimal(reader, "HT"),
                                Lt = SafeGetDecimal(reader, "LT"),
                                FileNo = SafeGetString(reader, "file_no"),
                                Ss = SafeGetDecimal(reader, "ss"),
                                SupBy = SafeGetString(reader, "sup_by"),
                                EstBy = SafeGetString(reader, "est_by"),
                                CPercentage = SafeGetDecimal(reader, "cpercentage"),
                                JobAssDate = SafeGetDateTime(reader, "Job_ass_date"),
                                StdCost = SafeGetDecimal(reader, "std_cost"),
                                TargetDate = SafeGetDateTime(reader, "target_date"),
                                ConBy = SafeGetString(reader, "con_by"),
                                Remarks = SafeGetString(reader, "remarks"),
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
                    "GetInProgressJobsDetail failed for costctr={costctr}, fundId={fundId}, contractor={contractor}, es={es}",
                    costctr,
                    fundId,
                    contractor,
                    es);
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

        private static DateTime? SafeGetDateTime(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;

            return reader.GetDateTime(ordinal);
        }

        private static decimal? SafeGetDecimal(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;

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
