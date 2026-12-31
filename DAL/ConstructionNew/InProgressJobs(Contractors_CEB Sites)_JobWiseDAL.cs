using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Data;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using MISReports_Api.Models.Accounts;

namespace MISReports_Api.DAL
{
    public class InProgressJobsJobWiseDAL
    {
        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"].ConnectionString;

        // PCINITIALDATA.DISTRICT is free text. These are confirmed misspellings/spacing variants of the
        // same district (their jobs belong to the same service depots). Keys are upper case without spaces.
        private static readonly Dictionary<string, string> DistrictAliases = new Dictionary<string, string>
        {
            { "GAMPAHA", "GAMPAHA" },
            { "GMAPAHA", "GAMPAHA" },
            { "NUWARAELIYA", "NUWARA ELIYA" }
        };

        private static string CanonicalDistrict(string district)
        {
            string key = district.Replace(" ", string.Empty).ToUpperInvariant();
            return DistrictAliases.TryGetValue(key, out var canonical) ? canonical : district;
        }

        public List<InProgressJobsJobWiseModel> GetInProgressJobs(string costCtr, string contractor, string district, string csc)
        {
            var result = new List<InProgressJobsJobWiseModel>();

            // All stored spellings of the selected district; empty for districts without aliases or "ALL".
            string canonicalDistrict = CanonicalDistrict(district);
            var variants = DistrictAliases.Where(a => a.Value == canonicalDistrict).Select(a => a.Key).ToList();

            const string query = @"
                SELECT DISTINCT
                    A.DISTRICT,
                    A.SERVICEDEPONAME,
                    A.ELECTORATE,
                    A.FILE_NO,
                    A.PROJECT_NO,
                    A.FUND_ID,
                    A.DECRP,
                    CASE
                        WHEN A.HT_33 IS NULL THEN A.LT_11
                        WHEN A.LT_11 IS NULL THEN A.HT_33
                        ELSE SUM(A.HT_33 + A.LT_11)
                    END AS HT,
                    SUM(
                        NVL(A.LT3_PHASE, 0) +
                        NVL(A.LTS_PHASE, 0) +
                        NVL(A.LT1_3, 0) +
                        NVL(A.ABC5W, 0) +
                        NVL(A.ABC4W, 0) +
                        NVL(A.ABCSECCT, 0)
                    ) AS LT,
                    CASE
                        WHEN A.AUG_SUB = 1 THEN 1
                        ELSE SUM(A.SUB_33 + A.SUB_11)
                    END AS SS,
                    A.SUP_BY,
                    (B.CPERCENTAGE / 100) AS CPERCENTAGE,
                    A.JOB_ASS_DATE,
                    C.STD_COST,
                    A.TARGET_DATE,
                    A.CON_BY,
                    (
                        SELECT D.REMARKS
                        FROM PCMILEDATES D
                        WHERE TRIM(D.PROJECT_NO) = TRIM(B.PROJECT_NO)
                          AND D.MILE_ID = B.MILE_ID
                          AND D.CPERCENTAGE = B.CPERCENTAGE
                          AND D.ENTER_DATE = B.DATE_LAST
                          AND D.DEPT_ID = B.DEPT_ID
                          AND D.DEPT_ID = :costctr
                    ) AS REMARKS,
                    A.CODE_NUMBER,
                    (
                        SELECT DEPT_NM
                        FROM GLDEPTM
                        WHERE DEPT_ID = :costctr
                    ) AS CCT_NAME
                FROM PCMILESUMARY B,
                     (
                         PCINITIALDATA A
                         LEFT OUTER JOIN PCESTHMT C
                             ON TRIM(A.FILE_NO) = TRIM(C.ESTIMATE_NO)
                            AND C.DEPT_ID = A.DEPT_ID
                     )
                WHERE A.DEPT_ID = B.DEPT_ID
                  AND TRIM(A.FILE_NO) = TRIM(B.PROJECT_NO)
                  AND TRIM(A.FILE_NO) = TRIM(C.ESTIMATE_NO)
                  AND B.CPERCENTAGE < 88
                  AND A.DEPT_ID = :costctr
                  AND TRIM(A.CON_BY) LIKE '%' || TRIM(:contractor) || '%'
                  AND (TRIM(A.DISTRICT) LIKE '%' || TRIM(:district) || '%'
                       OR REPLACE(UPPER(TRIM(A.DISTRICT)), ' ', '') IN (:district_alias1, :district_alias2))
                  AND TRIM(A.SERVICEDEPONAME) LIKE '%' || TRIM(:csc) || '%'
                GROUP BY
                    A.CON_BY,
                    A.DISTRICT,
                    A.SERVICEDEPONAME,
                    A.ELECTORATE,
                    A.FILE_NO,
                    A.SUP_BY,
                    A.JOB_ASS_DATE,
                    A.PROJECT_NO,
                    A.DECRP,
                    C.STD_COST,
                    A.FUND_ID,
                    B.CPERCENTAGE,
                    A.TARGET_DATE,
                    A.HT_33,
                    A.LT_11,
                    A.LT3_PHASE,
                    A.LTS_PHASE,
                    A.LT1_3,
                    A.ABC5W,
                    A.ABC4W,
                    A.ABCSECCT,
                    A.AUG_SUB,
                    B.PROJECT_NO,
                    B.MILE_ID,
                    A.SUB_33,
                    A.SUB_11,
                    B.DATE_LAST,
                    B.DEPT_ID,
                    A.CODE_NUMBER
                ORDER BY
                    A.CON_BY,
                    A.DISTRICT,
                    A.SERVICEDEPONAME,
                    A.ELECTORATE,
                    A.FILE_NO,
                    A.SUP_BY,
                    A.PROJECT_NO";

            using (var conn = new OracleConnection(_connectionString))
            using (var cmd = new OracleCommand(query, conn))
            {
                cmd.CommandType = CommandType.Text;
                cmd.BindByName = true; // :costctr is used 3 times in the query
                cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = costCtr });
                cmd.Parameters.Add(new OracleParameter("contractor", OracleDbType.Varchar2) { Value = contractor });
                cmd.Parameters.Add(new OracleParameter("district", OracleDbType.Varchar2) { Value = district });
                cmd.Parameters.Add(new OracleParameter("district_alias1", OracleDbType.Varchar2) { Value = (object)variants.ElementAtOrDefault(0) ?? DBNull.Value });
                cmd.Parameters.Add(new OracleParameter("district_alias2", OracleDbType.Varchar2) { Value = (object)variants.ElementAtOrDefault(1) ?? DBNull.Value });
                cmd.Parameters.Add(new OracleParameter("csc", OracleDbType.Varchar2) { Value = csc });

                conn.Open();
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        result.Add(new InProgressJobsJobWiseModel
                        {
                            District = GetString(reader, "DISTRICT"),
                            ServiceDepoName = GetString(reader, "SERVICEDEPONAME"),
                            Electorate = GetString(reader, "ELECTORATE"),
                            FileNo = GetString(reader, "FILE_NO"),
                            ProjectNo = GetString(reader, "PROJECT_NO"),
                            FundId = GetString(reader, "FUND_ID"),
                            Decrp = GetString(reader, "DECRP"),
                            Ht = GetSafeDecimal(reader, "HT"),
                            Lt = GetSafeDecimal(reader, "LT"),
                            Ss = GetSafeDecimal(reader, "SS"),
                            SupBy = GetString(reader, "SUP_BY"),
                            CPercentage = GetSafeDecimal(reader, "CPERCENTAGE"),
                            JobAssDate = GetDate(reader, "JOB_ASS_DATE"),
                            StdCost = GetSafeDecimal(reader, "STD_COST"),
                            TargetDate = GetDate(reader, "TARGET_DATE"),
                            ConBy = GetString(reader, "CON_BY"),
                            Remarks = GetString(reader, "REMARKS"),
                            CodeNumber = GetString(reader, "CODE_NUMBER"),
                            CctName = GetString(reader, "CCT_NAME")
                        });
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Distinct Contractors (CON_BY) and Districts (DISTRICT) available for the in-progress
        /// dataset of a cost centre. Uses the same joins and CPERCENTAGE &lt; 88 rule as the report,
        /// so every option returned yields at least one report row.
        /// </summary>
        public InProgressJobsFilterOptionsModel GetFilterOptions(string costCtr)
        {
            var contractors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var districts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            const string query = @"
                SELECT DISTINCT TRIM(A.CON_BY) AS CON_BY, TRIM(A.DISTRICT) AS DISTRICT
                FROM PCMILESUMARY B,
                     (
                         PCINITIALDATA A
                         LEFT OUTER JOIN PCESTHMT C
                             ON TRIM(A.FILE_NO) = TRIM(C.ESTIMATE_NO)
                            AND C.DEPT_ID = A.DEPT_ID
                     )
                WHERE A.DEPT_ID = B.DEPT_ID
                  AND TRIM(A.FILE_NO) = TRIM(B.PROJECT_NO)
                  AND TRIM(A.FILE_NO) = TRIM(C.ESTIMATE_NO)
                  AND B.CPERCENTAGE < 88
                  AND A.DEPT_ID = :costctr";

            using (var conn = new OracleConnection(_connectionString))
            using (var cmd = new OracleCommand(query, conn))
            {
                cmd.CommandType = CommandType.Text;
                cmd.BindByName = true;
                cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = costCtr });

                conn.Open();
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var con = GetString(reader, "CON_BY");
                        if (!string.IsNullOrWhiteSpace(con)) contractors.Add(con.Trim());

                        var dist = GetString(reader, "DISTRICT");
                        if (!string.IsNullOrWhiteSpace(dist)) districts.Add(CanonicalDistrict(dist.Trim()));
                    }
                }
            }

            return new InProgressJobsFilterOptionsModel
            {
                Contractors = contractors.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
                Districts = districts.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList()
            };
        }

        private static string GetString(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            return reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal).ToString();
        }

        /// <summary>
        /// Reads a date column. Returns null for NULL or for text that is not a parseable date.
        /// </summary>
        private static DateTime? GetDate(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;

            object value = reader.GetValue(ordinal);
            if (value is DateTime dt)
                return dt;

            return DateTime.TryParse(value.ToString(), out var parsed) ? parsed : (DateTime?)null;
        }

        /// <summary>
        /// Safely reads a NUMBER column as a nullable decimal (clamps precision to avoid
        /// OverflowException on Oracle NUMBERs wider than .NET decimal).
        /// </summary>
        private static decimal? GetSafeDecimal(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;

            OracleDecimal oraVal = reader.GetOracleDecimal(ordinal);
            oraVal = OracleDecimal.SetPrecision(oraVal, 28);

            return oraVal.Value;
        }
    }
}
