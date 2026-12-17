using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using Oracle.ManagedDataAccess.Client;
using MISReports_Api.Models.Accounts;
namespace MISReports_Api.DAL
{
    public class IssueJobsMaintEdlDAL
    {
        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"].ConnectionString;

        public List<IssueJobsMaintEdlModel> GetReport(string fromDate, string toDate, string matCode)
        {
            var result = new List<IssueJobsMaintEdlModel>();
            const string query = @"
                SELECT T1.mat_cd, T2.mat_nm,
                       (SELECT CASE WHEN lvl_no = 60 THEN parent_id ELSE Grp_comp END
                          FROM glcompm WHERE comp_id IN (SELECT comp_id FROM gldeptm WHERE dept_id = T3.dept_id)) AS division,
                       (SELECT CASE WHEN lvl_no = 60 THEN comp_id ELSE parent_id END
                          FROM glcompm WHERE comp_id IN (SELECT comp_id FROM gldeptm WHERE dept_id = T3.dept_id)) AS branch,
                       T3.dept_id,
                       SUM(CASE WHEN T1.add_deduct = 'F' THEN T1.trx_qty
                                WHEN T1.add_deduct = 'T' THEN -T1.trx_qty
                                ELSE 0.00 END) AS qty
                FROM inpostmt T1, inmatm T2, intrhmt T3
                WHERE T1.doc_no = T3.doc_no AND T1.doc_pf = T3.doc_pf AND T1.dept_id = T3.dept_id
                  AND T2.mat_cd = T1.mat_cd
                  AND T3.dept_id IN (SELECT dept_id FROM gldeptm WHERE comp_id IN
                        (SELECT comp_id FROM glcompm WHERE status = 2 AND
                           (parent_id LIKE 'DISCO%' OR Grp_comp LIKE 'DISCO%' OR comp_id LIKE 'DISCO%')))
                  AND T1.trx_dt >= TO_DATE(:fromdate,'yyyy/mm/dd')
                  AND T1.trx_dt <= TO_DATE(:todate,'yyyy/mm/dd')
                  AND T1.mat_cd LIKE :matcode || '%'
                  AND (T1.trx_type IN ('ISSUE','IS_CAN')
                       OR (T1.trx_type IN ('RECEIPT') AND T1.doc_pf IN ('RTV','RTV-CL')))
                  AND T3.issue_to IN (1, 5, 6)
                GROUP BY T1.mat_cd, T2.mat_nm, T3.dept_id
                ORDER BY 1, 2, 3, 4, 5";

            using (var conn = new OracleConnection(_connectionString))
            using (var cmd = new OracleCommand(query, conn))
            {
                cmd.CommandType = CommandType.Text;
                cmd.BindByName = true;
                cmd.Parameters.Add(new OracleParameter("fromdate", OracleDbType.Varchar2) { Value = fromDate });
                cmd.Parameters.Add(new OracleParameter("todate", OracleDbType.Varchar2) { Value = toDate });
                cmd.Parameters.Add(new OracleParameter("matcode", OracleDbType.Varchar2) { Value = matCode });

                conn.Open();
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        result.Add(new IssueJobsMaintEdlModel
                        {
                            MatCd = Str(reader["mat_cd"]),
                            MatNm = Str(reader["mat_nm"]),
                            Division = Str(reader["division"]),
                            Branch = Str(reader["branch"]),
                            DeptId = Str(reader["dept_id"]),
                            Qty = reader["qty"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(reader["qty"])
                        });
                    }
                }
            }
            return result;
        }

        private static string Str(object o) => o == DBNull.Value || o == null ? null : o.ToString();
    }
}
