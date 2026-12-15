using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using MISReports_Api.Models.Inventory;
using Oracle.ManagedDataAccess.Client;

namespace MISReports_Api.DAL
{
    public class MaterialFlowProvincialStoreDAL
    {
        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"].ConnectionString;

        // Converted from the JasperReports query: $P!{@costctr}, $P!{@matcode},
        // $P!{@fromDate}, $P!{@toDate} became the bind variables below.
        // Joins, trx-type filter, add/deduct CASE, provincial-store filter,
        // GROUP BY and ORDER BY are unchanged. The only addition is ESCAPE '\' on the
        // LIKE so that % and _ typed by a user are matched literally (prefix match).
        private const string Query = @"
            SELECT
                T3.des_dept_id AS c8,
                T1.mat_cd,
                T2.mat_nm,
                (SUM(CASE
                        WHEN T1.add_deduct = 'F' THEN T1.trx_qty
                        WHEN T1.add_deduct = 'T' THEN -T1.trx_qty
                        ELSE 0.00
                     END)) AS commited_cost,
                (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS CCT_NAME,
                (SELECT dept_nm FROM gldeptm WHERE dept_id = T3.des_dept_id) AS des_CCT_NAME,
                (SELECT comp_nm FROM glcompm
                  WHERE comp_id IN (SELECT comp_id FROM gldeptm WHERE dept_id = T3.des_dept_id)) AS area
            FROM inpostmt T1, inmatm T2, intrhmt T3
            WHERE T1.doc_no = T3.doc_no
              AND T1.doc_pf = T3.doc_pf
              AND T1.dept_id = T3.dept_id
              AND T2.mat_cd = T1.mat_cd
              AND T1.mat_cd LIKE :matcode || '%' ESCAPE '\'
              AND T1.trx_dt >= TO_DATE(:fromdate, 'yyyy/mm/dd')
              AND T1.trx_dt <= TO_DATE(:todate, 'yyyy/mm/dd')
              AND (T1.trx_type IN ('ISSUE', 'IS_CAN')
                   OR (T1.trx_type IN ('RECEIPT') AND T1.doc_pf IN ('RTV', 'RTV-CL')))
              AND T3.des_dept_id IN (
                    SELECT dept_id FROM gldeptm
                    WHERE comp_id IN (
                        SELECT comp_id FROM glcompm
                        WHERE status = 2
                          AND parent_id IN (SELECT comp_id FROM gldeptm WHERE dept_id = :costctr)))
            GROUP BY T3.des_dept_id, T1.mat_cd, T2.mat_nm
            ORDER BY 2, 1, 3";

        public List<MaterialFlowProvincialStoreModel> GetMaterialFlow(
            string matCode, string costCtr, string fromDate, string toDate)
        {
            var result = new List<MaterialFlowProvincialStoreModel>();

            // Escape LIKE wildcards so the input is treated as a literal prefix.
            string likeValue = matCode.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

            using (var conn = new OracleConnection(_connectionString))
            using (var cmd = new OracleCommand(Query, conn))
            {
                cmd.CommandType = CommandType.Text;
                cmd.BindByName = true; // :costctr is used twice
                cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = costCtr });
                cmd.Parameters.Add(new OracleParameter("matcode", OracleDbType.Varchar2) { Value = likeValue });
                cmd.Parameters.Add(new OracleParameter("fromdate", OracleDbType.Varchar2) { Value = fromDate });
                cmd.Parameters.Add(new OracleParameter("todate", OracleDbType.Varchar2) { Value = toDate });

                conn.Open();
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        result.Add(new MaterialFlowProvincialStoreModel
                        {
                            DesDeptId = reader["c8"] == DBNull.Value ? null : reader["c8"].ToString(),
                            MatCd = reader["mat_cd"] == DBNull.Value ? null : reader["mat_cd"].ToString(),
                            MatNm = reader["mat_nm"] == DBNull.Value ? null : reader["mat_nm"].ToString(),
                            CommitedCost = reader["commited_cost"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(reader["commited_cost"]),
                            CctName = reader["CCT_NAME"] == DBNull.Value ? null : reader["CCT_NAME"].ToString(),
                            DesCctName = reader["des_CCT_NAME"] == DBNull.Value ? null : reader["des_CCT_NAME"].ToString(),
                            Area = reader["area"] == DBNull.Value ? null : reader["area"].ToString()
                        });
                    }
                }
            }
            return result;
        }
    }
}
