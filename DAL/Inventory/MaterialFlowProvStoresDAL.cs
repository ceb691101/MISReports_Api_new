using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using Oracle.ManagedDataAccess.Client;
using MISReports_Api.Models.Accounts;
namespace MISReports_Api.DAL
{
    public class MaterialFlowProvStoresDAL
    {
        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"].ConnectionString;

        public List<MaterialFlowProvStoresModel> GetReport(string fromDate, string toDate, string costCtr, string subAc, string matCode)
        {
            var result = new List<MaterialFlowProvStoresModel>();
            const string query = @"
                SELECT DISTINCT T1.mat_cd, T1.trx_type, T1.doc_no, T1.doc_pf, T1.trx_dt,
                       CASE WHEN T2.is_ref IS NOT NULL THEN T2.is_ref ELSE T2.rc_ref END AS c6,
                       T2.ref_1, T2.ref_2, T2.ref_3, T2.ref_4, T2.is_ref,
                       T1.trx_qty,
                       (SELECT dept_nm FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS cct_name
                FROM inpostmt T1, intrhmt T2
                WHERE T1.doc_no = T2.doc_no
                  AND T1.doc_pf = T2.doc_pf
                  AND T1.dept_id = T2.dept_id
                  AND TRIM(T2.dept_id) = TRIM(:costctr)
                  AND TO_DATE(:fromdate,'yyyy/mm/dd') <= T1.trx_dt
                  AND TO_DATE(:todate,'yyyy/mm/dd') >= T1.trx_dt
                  AND (T1.trx_type IN ('ISSUE     ', 'IS_CAN    ') OR T1.doc_pf IN ('RTV', 'RTV-CL'))
                  AND TRIM(:subac) = TRIM(T2.des_dept_id)
                  AND T1.mat_cd LIKE '%' || :matcode || '%'
                ORDER BY 2 ASC, 3 ASC, 1 ASC, 7 ASC, 4 ASC, 5 ASC, 6 ASC, 8 ASC, 9 ASC, 10 ASC, 11 ASC";

            using (var conn = new OracleConnection(_connectionString))
            using (var cmd = new OracleCommand(query, conn))
            {
                cmd.CommandType = CommandType.Text;
                cmd.BindByName = true; // repeated named params
                cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = costCtr });
                cmd.Parameters.Add(new OracleParameter("fromdate", OracleDbType.Varchar2) { Value = fromDate });
                cmd.Parameters.Add(new OracleParameter("todate", OracleDbType.Varchar2) { Value = toDate });
                cmd.Parameters.Add(new OracleParameter("subac", OracleDbType.Varchar2) { Value = subAc });
                cmd.Parameters.Add(new OracleParameter("matcode", OracleDbType.Varchar2) { Value = matCode });

                conn.Open();
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        result.Add(new MaterialFlowProvStoresModel
                        {
                            MatCd = Str(reader["mat_cd"]),
                            TrxType = Str(reader["trx_type"]),
                            DocNo = Str(reader["doc_no"]),
                            DocPf = Str(reader["doc_pf"]),
                            TrxDate = reader["trx_dt"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(reader["trx_dt"]),
                            RefC6 = Str(reader["c6"]),
                            Ref1 = Str(reader["ref_1"]),
                            Ref2 = Str(reader["ref_2"]),
                            Ref3 = Str(reader["ref_3"]),
                            Ref4 = Str(reader["ref_4"]),
                            IsRef = Str(reader["is_ref"]),
                            TrxQty = reader["trx_qty"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(reader["trx_qty"]),
                            CctName = Str(reader["cct_name"])
                        });
                    }
                }
            }
            return result;
        }

        private static string Str(object o) => o == DBNull.Value || o == null ? null : o.ToString();
    }
}
