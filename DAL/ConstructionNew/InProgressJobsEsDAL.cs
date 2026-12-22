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
    public class InProgressJobsEsDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        private const string EsOptionsSql = @"
            SELECT DISTINCT TRIM(A.sup_by) AS val
              FROM pcmilesumary B,
                   pcinitialdata A
             WHERE A.dept_id = B.dept_id
               AND TRIM(A.file_no) = TRIM(B.project_no)
               AND B.cpercentage < 88
               AND TRIM(A.dept_id) = TRIM(:costctr)
               AND A.sup_by IS NOT NULL
               AND LOWER(TRIM(A.sup_by)) <> 'null'
             ORDER BY 1";

        private static string BuildReportSql(bool hasEsFilter)
        {
            string esClause = hasEsFilter
                ? "AND TRIM(A.sup_by) LIKE '%' || TRIM(:es) || '%'"
                : "AND A.sup_by IS NOT NULL";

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
                   (CASE
                        WHEN A.AUG_SUB = 1 THEN 1
                        ELSE SUM(A.sub_33 + A.sub_11)
                    END) AS ss,
                   A.con_by,
                   A.sup_by,
                   (B.cpercentage / 100) AS cpercentage,
                   A.Job_ass_date,
                   C.std_cost,
                   A.target_date,
                   '' AS remarks,
                   (SELECT MAX(dept_nm) FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS CCT_NAME
              FROM pcmilesumary B,
                   pcinitialdata A
                   LEFT OUTER JOIN pcesthmt C
                     ON TRIM(A.file_no) = TRIM(C.estimate_no)
                    AND C.dept_id = A.dept_id
             WHERE A.dept_id = B.dept_id
               AND TRIM(A.file_no) = TRIM(B.project_no)
               AND B.cpercentage < 88
               {esClause}
               AND TRIM(A.dept_id) = TRIM(:costctr)
             GROUP BY A.sup_by,
                      A.con_by,
                      A.file_no,
                      A.Job_ass_date,
                      A.project_no,
                      A.decrp,
                      C.std_cost,
                      A.fund_id,
                      B.cpercentage,
                      A.target_date,
                      A.district,
                      A.servicedeponame,
                      A.electorate,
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
                      B.project_no,
                      B.mile_id
             ORDER BY A.sup_by, A.project_no";
        }

        public async Task<List<string>> GetEsOptions(string costctr)
        {
            if (string.IsNullOrWhiteSpace(costctr))
                throw new ArgumentException("Cost center is required.", nameof(costctr));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            var result = new List<string>();
            using (var conn = new OracleConnection(_connectionString))
            using (var cmd = new OracleCommand(EsOptionsSql, conn))
            {
                cmd.CommandType = CommandType.Text;
                cmd.BindByName = true;
                cmd.CommandTimeout = 60;
                cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = costctr.Trim() });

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

        public async Task<List<InProgressJobsEsModel>> GetInProgressJobsEs(string costctr, string es = null)
        {
            if (string.IsNullOrWhiteSpace(costctr))
                throw new ArgumentException("Cost center is required.", nameof(costctr));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            string trimmedCostCtr = costctr.Trim();
            string trimmedEs = string.IsNullOrWhiteSpace(es) || es.Trim().Equals("ALL", StringComparison.OrdinalIgnoreCase)
                ? null
                : es.Trim();

            string sql = BuildReportSql(trimmedEs != null);
            var list = new List<InProgressJobsEsModel>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.CommandTimeout = 180;
                    cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = trimmedCostCtr });
                    if (trimmedEs != null)
                    {
                        cmd.Parameters.Add(new OracleParameter("es", OracleDbType.Varchar2) { Value = trimmedEs });
                    }

                    await conn.OpenAsync();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            list.Add(new InProgressJobsEsModel
                            {
                                District = SafeGetString(reader, "district"),
                                ServiceDepoName = SafeGetString(reader, "servicedeponame"),
                                Electorate = SafeGetString(reader, "electorate"),
                                ProjectNo = SafeGetString(reader, "project_no"),
                                FundId = SafeGetString(reader, "fund_id"),
                                Decrp = SafeGetString(reader, "decrp"),
                                Ht = SafeGetDecimal(reader, "HT"),
                                Lt = SafeGetDecimal(reader, "LT"),
                                Ss = SafeGetDecimal(reader, "ss"),
                                ConBy = SafeGetString(reader, "con_by"),
                                SupBy = SafeGetString(reader, "sup_by"),
                                CPercentage = SafeGetDecimal(reader, "cpercentage"),
                                JobAssDate = SafeGetDateTime(reader, "Job_ass_date"),
                                StdCost = SafeGetDecimal(reader, "std_cost"),
                                TargetDate = SafeGetDateTime(reader, "target_date"),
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
                logger.Error(ex, "GetInProgressJobsEs failed for costctr={costctr}, es={es}", costctr, es);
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
