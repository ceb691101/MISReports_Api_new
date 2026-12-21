using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using MISReports_Api.Models.Accounts;

namespace MISReports_Api.DAL
{
    public class ConstructionCompletedPeriodicalDAL
    {
        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"].ConnectionString;

        // Empty filter values mean "all": the filter is simply left out of the SQL.
        //
        // Notes vs. the original Jasper SQL:
        //  * HT / LT / S/S are taken per job, not SUM()'d. The original grouped by every one of
        //    those columns while joining pcmiledates (many rows per job), so SUM() only multiplied
        //    each job's value by its number of milestone rows.
        //  * The AGA sub-query reused alias "A" for glcompm, hiding pcinitialdata.area_code;
        //    it now uses its own alias so it reads the job's area code.
        public List<ConstructionCompletedPeriodicalModel> GetReport(
            string costCtr, string fundId, string contractor, string es, string district,
            string fromDate, string toDate)
        {
            var result = new List<ConstructionCompletedPeriodicalModel>();

            string compDateSql = @"(SELECT MAX(d1.enter_date) FROM pcmiledates d1
                                    WHERE TRIM(A.file_no) = TRIM(d1.project_no) AND d1.dept_id = A.dept_id
                                      AND TRIM(d1.cpercentage) = 88)";

            string filters = "";
            if (!string.IsNullOrEmpty(fundId)) filters += " AND TRIM(A.fund_id) LIKE '%' || TRIM(:fundid) || '%'";
            if (!string.IsNullOrEmpty(contractor)) filters += " AND TRIM(A.con_by) LIKE '%' || TRIM(:contractor) || '%'";
            if (!string.IsNullOrEmpty(es)) filters += " AND TRIM(A.sup_by) LIKE '%' || TRIM(:es) || '%'";
            if (!string.IsNullOrEmpty(district)) filters += " AND TRIM(A.district) = TRIM(:district)";

            string query = @"
                SELECT DISTINCT A.district, A.servicedeponame, A.electorate, A.project_no, A.fund_id, A.decrp,
                       NVL(A.HT_33, 0) + NVL(A.LT_11, 0) AS ht,
                       NVL(A.LT3_Phase, 0) + NVL(A.LTS_Phase, 0) + NVL(A.LT1_3, 0)
                         + NVL(A.ABC5W, 0) + NVL(A.ABC4W, 0) + NVL(A.ABCSECCT, 0) AS lt,
                       (CASE WHEN A.AUG_SUB = 1 THEN 1 ELSE NVL(A.sub_33, 0) + NVL(A.sub_11, 0) END) AS ss,
                       A.con_by, A.sup_by,
                       (SELECT MAX(B.cpercentage) FROM pcmiledates d1
                         WHERE TRIM(A.file_no) = TRIM(d1.project_no) AND d1.dept_id = A.dept_id) AS cpercentage,
                       C.std_cost, A.est_by,
                       " + compDateSql + @" AS comp_date,
                       (SELECT MAX(g.comp_nm) FROM glcompm g
                         WHERE g.comp_id IN (SELECT comp_id FROM gldeptm WHERE dept_id = A.area_code)) AS area_name,
                       (SELECT dept_nm FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS cct_name
                FROM pcmilesumary B, pcmiledates d,
                     (pcinitialdata A LEFT OUTER JOIN pcesthmt C
                        ON TRIM(A.file_no) = TRIM(C.estimate_no) AND C.dept_id = A.dept_id)
                WHERE TRIM(A.dept_id) = TRIM(B.dept_id)
                  AND TRIM(A.file_no) = TRIM(B.project_no)
                  AND B.dept_id = C.dept_id
                  AND B.dept_id = d.dept_id
                  AND TRIM(B.project_no) = TRIM(C.estimate_no)
                  AND TRIM(C.estimate_no) = TRIM(d.project_no)
                  AND TRIM(d.project_no) = TRIM(B.project_no)
                  AND TRIM(A.dept_id) = TRIM(:costctr)"
                + filters + @"
                  AND " + compDateSql + @" >= TO_DATE(:fromdate,'yyyy/mm/dd')
                  AND " + compDateSql + @" <= TO_DATE(:todate,'yyyy/mm/dd')
                  AND (B.cpercentage >= 88 AND B.cpercentage <= 100)
                ORDER BY A.district, A.servicedeponame, A.electorate, A.fund_id, A.project_no,
                         A.con_by, A.sup_by, A.est_by";

            using (var conn = new OracleConnection(_connectionString))
            using (var cmd = new OracleCommand(query, conn))
            {
                cmd.CommandType = CommandType.Text;
                cmd.BindByName = true;
                cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = costCtr });
                if (!string.IsNullOrEmpty(fundId)) cmd.Parameters.Add(new OracleParameter("fundid", OracleDbType.Varchar2) { Value = fundId });
                if (!string.IsNullOrEmpty(contractor)) cmd.Parameters.Add(new OracleParameter("contractor", OracleDbType.Varchar2) { Value = contractor });
                if (!string.IsNullOrEmpty(es)) cmd.Parameters.Add(new OracleParameter("es", OracleDbType.Varchar2) { Value = es });
                if (!string.IsNullOrEmpty(district)) cmd.Parameters.Add(new OracleParameter("district", OracleDbType.Varchar2) { Value = district });
                cmd.Parameters.Add(new OracleParameter("fromdate", OracleDbType.Varchar2) { Value = fromDate });
                cmd.Parameters.Add(new OracleParameter("todate", OracleDbType.Varchar2) { Value = toDate });

                conn.Open();
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        result.Add(new ConstructionCompletedPeriodicalModel
                        {
                            District = Str(reader, "district"),
                            ServiceDepoName = Str(reader, "servicedeponame"),
                            Electorate = Str(reader, "electorate"),
                            ProjectNo = Str(reader, "project_no"),
                            FundId = Str(reader, "fund_id"),
                            Decrp = Str(reader, "decrp"),
                            Ht = Dec(reader, "ht"),
                            Lt = Dec(reader, "lt"),
                            Ss = Dec(reader, "ss"),
                            ConBy = Str(reader, "con_by"),
                            SupBy = Str(reader, "sup_by"),
                            CPercentage = Dec(reader, "cpercentage"),
                            StdCost = Dec(reader, "std_cost"),
                            EstBy = Str(reader, "est_by"),
                            CompDate = reader["comp_date"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(reader["comp_date"]),
                            AreaName = Str(reader, "area_name"),
                            CctName = Str(reader, "cct_name")
                        });
                    }
                }
            }
            return result;
        }

        private static string Str(OracleDataReader r, string col)
        {
            var v = r[col];
            return v == DBNull.Value ? null : v.ToString();
        }

        // Reads NUMBER columns safely (plain Convert.ToDecimal can overflow on high-precision values).
        // Some of these columns may be stored as text; fall back to parsing in that case.
        private static decimal? Dec(OracleDataReader r, string col)
        {
            int o = r.GetOrdinal(col);
            if (r.IsDBNull(o)) return null;
            var t = r.GetFieldType(o);
            if (t == typeof(string))
                return decimal.TryParse(r.GetString(o), out var d) ? d : (decimal?)null;
            return OracleDecimal.SetPrecision(r.GetOracleDecimal(o), 28).Value;
        }
    }
}
