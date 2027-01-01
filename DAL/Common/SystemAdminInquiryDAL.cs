using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using Oracle.ManagedDataAccess.Client;
using MISReports_Api.Models.Accounts;
namespace MISReports_Api.DAL
{
    public class SystemAdminInquiryDAL
    {
        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"].ConnectionString;

        public List<SystemAdminInquiryModel> GetSystemAdminInquiry(string costCtr)
        {
            var result = new List<SystemAdminInquiryModel>();

            const string query = @"
                SELECT
                    format_cd,
                    ord_sieries,
                    first_no,
                    nof_docs,
                    next_doc_no,
                    CASE
                        WHEN next_doc_no LIKE '%/' || TO_CHAR(SYSDATE, 'YY') || '/%'
                        THEN 'OK'
                        ELSE 'Not Transfer'
                    END AS subTitle,
                    modi_by,
                    modi_dt,
                    TO_CHAR(SYSDATE, 'YYYY') AS Year,
                    (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS CCT_NAME,
                    inc_doc_no,
                    last_inc_no,
                    status
                FROM saordsrm
                WHERE dept_id = :costctr
                  AND status = 2
                ORDER BY
                    format_cd,
                    ord_sieries DESC";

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
                        result.Add(new SystemAdminInquiryModel
                        {
                            FormatCd = reader["format_cd"] == DBNull.Value ? null : reader["format_cd"].ToString().Trim(),
                            OrdSieries = reader["ord_sieries"] == DBNull.Value ? (int?)null : Convert.ToInt32(reader["ord_sieries"]),
                            FirstNo = reader["first_no"] == DBNull.Value ? null : reader["first_no"].ToString().Trim(),
                            NofDocs = reader["nof_docs"] == DBNull.Value ? (int?)null : Convert.ToInt32(reader["nof_docs"]),
                            NextDocNo = reader["next_doc_no"] == DBNull.Value ? null : reader["next_doc_no"].ToString().Trim(),
                            SubTitle = reader["subTitle"] == DBNull.Value ? null : reader["subTitle"].ToString().Trim(),
                            ModiBy = reader["modi_by"] == DBNull.Value ? null : reader["modi_by"].ToString().Trim(),
                            ModiDt = reader["modi_dt"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(reader["modi_dt"]),
                            Year = reader["Year"] == DBNull.Value ? null : reader["Year"].ToString().Trim(),
                            CctName = reader["CCT_NAME"] == DBNull.Value ? null : reader["CCT_NAME"].ToString().Trim(),
                            IncDocNo = reader["inc_doc_no"] == DBNull.Value ? null : reader["inc_doc_no"].ToString().Trim(),
                            LastIncNo = reader["last_inc_no"] == DBNull.Value ? null : reader["last_inc_no"].ToString().Trim(),
                            Status = reader["status"] == DBNull.Value ? (int?)null : Convert.ToInt32(reader["status"])
                        });
                    }
                }
            }
            return result;
        }
    }
}
