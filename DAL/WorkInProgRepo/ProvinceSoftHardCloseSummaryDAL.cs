using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using Oracle.ManagedDataAccess.Client;
using MISReports_Api.Models;

namespace MISReports_Api.DAL
{
    /// <summary>"Province wise soft/hard close summary as at now" (Work In Progress).</summary>
    public class ProvinceSoftHardCloseSummaryDAL
    {
        private readonly string _connectionString;

        public ProvinceSoftHardCloseSummaryDAL()
        {
            ConnectionStringSettings settings = ConfigurationManager.ConnectionStrings["HQOracle"];
            if (settings == null || string.IsNullOrWhiteSpace(settings.ConnectionString))
                throw new ConfigurationErrorsException("The 'HQOracle' connection string is missing or empty in Web.config.");
            _connectionString = settings.ConnectionString;
        }

        private static string GetString(OracleDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? null : Convert.ToString(r.GetValue(i)).Trim();
        }

        private static int GetInt(OracleDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? 0 : Convert.ToInt32(r.GetValue(i));
        }

        public List<ProvinceSoftHardCloseSummaryModel> GetReport(string compId)
        {
            if (string.IsNullOrWhiteSpace(compId))
                throw new ArgumentException("Province is required.", nameof(compId));

            // Same logic as the Jasper report:
            //  WIP        = jobs of the cost centre with status <> 3
            //  Hard close = jobs with status = 3
            //  Soft close = jobs with apr_dt1 between 2015/01/01 and today
            const string query = @"
SELECT t1.dept_id,
       (SELECT MAX(dept_nm) FROM gldeptm WHERE dept_id = t1.dept_id) AS cct_name,
       COUNT(t1.project_no) AS wip_as_at,
       (SELECT COUNT(t2.project_no) FROM pcesthmt t2
         WHERE t2.status = 3 AND t2.dept_id = t1.dept_id) AS hclosed_job,
       (SELECT COUNT(t2.project_no) FROM pcesthmt t2
         WHERE t2.apr_dt1 >= TO_DATE('2015/01/01', 'yyyy/mm/dd')
           AND t2.apr_dt1 <  TRUNC(SYSDATE) + 1
           AND t2.dept_id = t1.dept_id) AS sclosed_job,
       (SELECT MAX(comp_nm) FROM glcompm WHERE TRIM(comp_id) = :compid) AS comp_nm
FROM   pcesthmt t1
WHERE  t1.status <> 3
  AND  t1.dept_id IN (SELECT dept_id FROM gldeptm
                       WHERE comp_id IN (SELECT comp_id FROM glcompm
                                          WHERE TRIM(parent_id) = :compid OR TRIM(comp_id) = :compid))
GROUP BY t1.dept_id
ORDER BY t1.dept_id";

            var result = new List<ProvinceSoftHardCloseSummaryModel>();

            using (var conn = new OracleConnection(_connectionString))
            using (var cmd = new OracleCommand(query, conn))
            {
                cmd.CommandType = CommandType.Text;
                cmd.BindByName = true;
                cmd.Parameters.Add("compid", OracleDbType.Varchar2).Value = compId.Trim();

                conn.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        result.Add(new ProvinceSoftHardCloseSummaryModel
                        {
                            DeptId = GetString(r, "DEPT_ID"),
                            CctName = GetString(r, "CCT_NAME"),
                            WipJobs = GetInt(r, "WIP_AS_AT"),
                            SoftCloseJobs = GetInt(r, "SCLOSED_JOB"),
                            HardCloseJobs = GetInt(r, "HCLOSED_JOB"),
                            CompName = GetString(r, "COMP_NM")
                        });
                    }
                }
            }

            return result;
        }
    }
}
