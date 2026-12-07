using MISReports_Api.Models;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.Threading.Tasks;

namespace MISReports_Api.DAL
{
    public class WorkInProgressMonthlyAreaDAL
    {
        public async Task<List<WorkInProgressMonthlyAreaModel>> GetWorkInProgressMonthlyArea(string compId, string year, string month)
        {
            var resultList = new List<WorkInProgressMonthlyAreaModel>();
            Exception lastException = null;

            Debug.WriteLine($"GetWorkInProgressMonthlyArea started for compId: {compId}, year: {year}, month: {month}");

            string[] connectionStringNames = { "HQOracle" };

            foreach (var connectionStringName in connectionStringNames)
            {
                try
                {
                    string connectionString = ConfigurationManager.ConnectionStrings[connectionStringName]?.ConnectionString;
                    if (string.IsNullOrEmpty(connectionString))
                        continue;

                    using (var conn = new OracleConnection(connectionString))
                    {
                        await conn.OpenAsync();

                        string sql = @"
SELECT  T2.log_yr   AS c1,
        T2.log_mth  AS c2,
        T2.doc_pf   AS c3,
        T2.doc_no   AS c4,
        T2.acct_dt  AS c5,
        SUM(CASE WHEN T3.add_ded = 'DED' THEN T3.trx_amt ELSE NULL END) AS c6,
        (CASE WHEN T1.res_type IS NULL OR T1.res_type LIKE '%MAT%' THEN 'MAT'
              WHEN T1.res_type LIKE 'LABOUR%' THEN 'LAB'
              ELSE 'OTHER' END) AS c7,
        SUM(CASE WHEN T3.add_ded = 'ADD' THEN T3.trx_amt ELSE NULL END) AS c8,
        T3.project_no AS c9,
        T4.cat_cd     AS c10,
        T4.dept_id    AS dept_id,
        (SELECT comp_nm FROM glcompm WHERE comp_id = :compid) AS cct_name
FROM    glvochmt T2,
        pcesthmt T4,
        (pctrxdmt T3 LEFT OUTER JOIN pcrsgrpm T1 ON T3.res_cd = T1.res_cd)
WHERE   T3.doc_no = T2.doc_no
  AND   T3.doc_pf = T2.doc_pf
  AND   T4.project_no = T3.project_no
  AND   T2.log_yr  = :repyear
  AND   T2.log_mth = :repmonth
  AND   T4.cat_cd NOT IN ('MAIN','BDJ','7840','LSF','MAINTENANCE','AMU','MDR')
  AND   T2.dept_id = T4.dept_id
  AND   T4.dept_id IN (SELECT dept_id
                         FROM gldeptm
                        WHERE comp_id IN (SELECT comp_id
                                            FROM glcompm
                                           WHERE comp_id = :compid OR parent_id = :compid))
GROUP BY T2.log_yr, T2.log_mth, T4.dept_id, T3.project_no, T4.cat_cd, T2.doc_no, T2.doc_pf, T2.acct_dt,
         (CASE WHEN T1.res_type IS NULL OR T1.res_type LIKE '%MAT%' THEN 'MAT'
               WHEN T1.res_type LIKE 'LABOUR%' THEN 'LAB'
               ELSE 'OTHER' END)
ORDER BY T4.dept_id ASC, T3.project_no ASC, T4.cat_cd ASC, T2.doc_no ASC, T2.doc_pf ASC, T2.acct_dt ASC,
         (CASE WHEN T1.res_type IS NULL OR T1.res_type LIKE '%MAT%' THEN 'MAT'
               WHEN T1.res_type LIKE 'LABOUR%' THEN 'LAB'
               ELSE 'OTHER' END) ASC";

                        using (var cmd = new OracleCommand(sql, conn))
                        {
                            cmd.BindByName = true;
                            cmd.Parameters.Add("compid", OracleDbType.Varchar2).Value = compId;
                            cmd.Parameters.Add("repyear", OracleDbType.Varchar2).Value = year;
                            cmd.Parameters.Add("repmonth", OracleDbType.Varchar2).Value = month;

                            using (var reader = await cmd.ExecuteReaderAsync())
                            {
                                while (await reader.ReadAsync())
                                {
                                    resultList.Add(new WorkInProgressMonthlyAreaModel
                                    {
                                        LogYr = reader["c1"] == DBNull.Value ? null : reader["c1"].ToString(),
                                        LogMth = reader["c2"] == DBNull.Value ? null : reader["c2"].ToString(),
                                        DocPf = reader["c3"] == DBNull.Value ? null : reader["c3"].ToString().Trim(),
                                        DocNo = reader["c4"] == DBNull.Value ? null : reader["c4"].ToString().Trim(),
                                        AcctDt = reader["c5"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(reader["c5"]),
                                        DedAmount = reader["c6"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(reader["c6"]),
                                        ResType = reader["c7"] == DBNull.Value ? null : reader["c7"].ToString(),
                                        AddAmount = reader["c8"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(reader["c8"]),
                                        ProjectNo = reader["c9"] == DBNull.Value ? null : reader["c9"].ToString().Trim(),
                                        CatCd = reader["c10"] == DBNull.Value ? null : reader["c10"].ToString().Trim(),
                                        DeptId = reader["dept_id"] == DBNull.Value ? null : reader["dept_id"].ToString().Trim(),
                                        CctName = reader["cct_name"] == DBNull.Value ? null : reader["cct_name"].ToString()
                                    });
                                }
                            }
                        }

                        return resultList;
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"GetWorkInProgressMonthlyArea failed: {ex.Message}");
                    lastException = ex;
                }
            }

            if (lastException != null)
                throw new Exception("All DB connections failed", lastException);

            return resultList;
        }
    }
}
