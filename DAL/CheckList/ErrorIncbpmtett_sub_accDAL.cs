using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using MISReports_Api.Models;
using NLog;
using Oracle.ManagedDataAccess.Client;

namespace MISReports_Api.DAL
{
    public class ErrorIncbpmtett_sub_accDAL
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"].ConnectionString;

        // fromDate and toDate must be in yyyy/MM/dd format to match the TO_DATE mask.
        public List<ErrorIncbpmtett_sub_acc> GetErrorIncbpmtett_sub_acc(string fromDate, string toDate)
        {
            var result = new List<ErrorIncbpmtett_sub_acc>();

            const string query = @"
                SELECT
                    T1.dept_id,
                    T1.GL_CD,
                    (
                        TRIM(T3.sub_ac) ||
                        CASE
                            WHEN T3.Status = 1 THEN ' -New'
                            WHEN T3.Status = 2 THEN ' -Active'
                            WHEN T3.Status = 3 THEN ' -InActive'
                            ELSE 'UNKNOWN'
                        END
                    ) AS sub_ac,
                    T2.doc_no,
                    T2.doc_dt,
                    T1.dr_amt,
                    T1.cr_amt
                FROM CBPMTEtT T1,
                     CBPMThtT T2,
                     GLSUBACM T3
                WHERE T1.GL_CD = T3.GL_CD
                  AND T1.doc_no = T2.doc_no
                  AND T1.doc_pf = T2.doc_pf
                  AND T1.dept_id = T2.dept_id
                  AND T1.sub_ac IS NULL
                  AND T2.doc_dt >= TO_DATE(:fromDate, 'yyyy/mm/dd')
                  AND T2.doc_dt <= TO_DATE(:toDate, 'yyyy/mm/dd')
                ORDER BY
                    T1.dept_id,
                    T1.GL_CD,
                    T2.doc_dt";

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(query, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.Parameters.Add(new OracleParameter("fromDate", OracleDbType.Varchar2) { Value = fromDate });
                    cmd.Parameters.Add(new OracleParameter("toDate", OracleDbType.Varchar2) { Value = toDate });

                    conn.Open();
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            result.Add(new ErrorIncbpmtett_sub_acc
                            {
                                DeptId = reader["dept_id"] == DBNull.Value ? null : reader["dept_id"].ToString(),
                                GlCd = reader["GL_CD"] == DBNull.Value ? null : reader["GL_CD"].ToString(),
                                SubAc = reader["sub_ac"] == DBNull.Value ? null : reader["sub_ac"].ToString(),
                                DocNo = reader["doc_no"] == DBNull.Value ? null : reader["doc_no"].ToString(),
                                DocDt = reader["doc_dt"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(reader["doc_dt"]),
                                DrAmt = reader["dr_amt"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(reader["dr_amt"]),
                                CrAmt = reader["cr_amt"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(reader["cr_amt"])
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "GetErrorIncbpmtett_sub_acc failed. fromDate={fromDate}, toDate={toDate}", fromDate, toDate);
                throw;
            }

            return result;
        }
    }
}
