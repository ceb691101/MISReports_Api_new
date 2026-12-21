using System.Configuration;
using MISReports_Api.Models.ConstructionNew;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;

namespace MISReports_Api.DAL.ConstructionNew
{
    public class JobsPendingHandoverDAL
    {
        private const string EligibleJobs = @"
            FROM pcinitialdata A
            JOIN pcmilesumary B ON A.dept_id = B.dept_id
                AND TRIM(A.file_no) = TRIM(B.project_no)
            WHERE TRIM(A.dept_id) = :costctr
              AND B.cpercentage >= 88 AND B.cpercentage < 95
              AND TRIM(A.fund_id) LIKE '%' || TRIM(:fundId) || '%'
              AND TRIM(A.sup_by) LIKE '%' || TRIM(:es) || '%'
              AND TRIM(A.district) LIKE '%' || TRIM(:district) || '%' ";

        private const string OptionsSql = @"
            SELECT DISTINCT TRIM(A.fund_id), TRIM(A.sup_by), TRIM(A.district) "
            + EligibleJobs;

        private const string ReportSql = @"
            SELECT DISTINCT A.district, A.file_no, A.sup_by, A.project_no,
                   A.fund_id, A.decrp, B.cpercentage / 100 AS cpercentage,
                   (SELECT MAX(d.enter_date) FROM pcmiledates d
                     WHERE TRIM(A.file_no) = TRIM(d.project_no)
                       AND d.dept_id = A.dept_id AND d.cpercentage = 88) AS comp_date,
                   (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS cct_name "
            + EligibleJobs + @"
            GROUP BY A.district, A.sup_by, A.fund_id, A.project_no, A.file_no,
                     A.decrp, B.cpercentage, A.dept_id
            ORDER BY A.sup_by, A.fund_id, A.project_no";

        public async Task<object> Load(string costctr, string fundId, string es, string district, bool options)
        {
            using (var conn = new OracleConnection(ConfigurationManager.ConnectionStrings["HQOracle"].ConnectionString))
            using (var cmd = new OracleCommand(options ? OptionsSql : ReportSql, conn))
            {
                cmd.BindByName = true;
                cmd.CommandTimeout = 180;
                cmd.Parameters.Add("costctr", OracleDbType.Varchar2).Value = costctr.Trim();
                cmd.Parameters.Add("fundId", OracleDbType.Varchar2).Value = fundId ?? "";
                cmd.Parameters.Add("es", OracleDbType.Varchar2).Value = es ?? "";
                cmd.Parameters.Add("district", OracleDbType.Varchar2).Value = district ?? "";
                await conn.OpenAsync();
                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    if (options)
                    {
                        var funds = new SortedSet<string>();
                        var supervisors = new SortedSet<string>();
                        var districts = new SortedSet<string>();
                        while (await reader.ReadAsync())
                        {
                            funds.Add(reader.GetString(0));
                            supervisors.Add(reader.GetString(1));
                            districts.Add(reader.GetString(2));
                        }
                        return new { funds, supervisors, districts };
                    }

                    var jobs = new List<JobsPendingHandoverModel>();
                    while (await reader.ReadAsync())
                    {
                        jobs.Add(new JobsPendingHandoverModel
                        {
                            District = reader["district"].ToString().Trim(),
                            FileNo = reader["file_no"].ToString().Trim(),
                            SupBy = reader["sup_by"].ToString().Trim(),
                            ProjectNo = reader["project_no"].ToString().Trim(),
                            FundId = reader["fund_id"].ToString().Trim(),
                            Decrp = reader["decrp"].ToString().Trim(),
                            CPercentage = Convert.ToDecimal(reader["cpercentage"]),
                            CompDate = reader["comp_date"] == DBNull.Value ? null :
                                Convert.ToDateTime(reader["comp_date"]).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                            CctName = reader["cct_name"].ToString().Trim()
                        });
                    }
                    return jobs;
                }
            }
        }
    }
}
