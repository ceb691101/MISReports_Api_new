using MISReports_Api.Models;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.Threading.Tasks;

namespace MISReports_Api.DAL
{
    public class MaintenanceWorkInProgressRepository
    {
        public async Task<List<MaintenanceWorkInProgressModel>> GetMaintenanceWorkInProgress(string costCtr, string year, string month)
        {
            var resultList = new List<MaintenanceWorkInProgressModel>();
            Exception lastException = null;

            Debug.WriteLine($"GetMaintenanceWorkInProgress started for costCtr: {costCtr}, year: {year}, month: {month}");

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
        T3.project_no  AS c9,
        T4.fund_source AS c10,
        (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS cct_name
FROM    glvochmt T2,
        pcesthmt T4,
        (pctrxdmt T3 LEFT OUTER JOIN pcrsgrpm T1 ON T3.res_cd = T1.res_cd)
WHERE   TRIM(T3.doc_no) = TRIM(T2.doc_no)
  AND   TRIM(T3.doc_pf) = TRIM(T2.doc_pf)
  AND   TRIM(T4.project_no) = TRIM(T3.project_no)
  AND   T2.dept_id = T4.dept_id
  AND   (T4.cat_cd LIKE 'MAIN%' OR T4.cat_cd LIKE 'MTN%'
         OR T4.cat_cd IN ('MTN','MNT','PSF','AMU','EMU','FSM','MAINT','MTN_TL','MDR'))
  AND   T2.log_yr  = :repyear
  AND   T2.log_mth = :repmonth
  AND   T2.dept_id = :costctr
GROUP BY T2.log_yr, T2.log_mth, T3.project_no, T4.fund_source, T2.doc_no, T2.doc_pf, T2.acct_dt,
         (CASE WHEN T1.res_type IS NULL OR T1.res_type LIKE '%MAT%' THEN 'MAT'
               WHEN T1.res_type LIKE 'LABOUR%' THEN 'LAB'
               ELSE 'OTHER' END)
ORDER BY T3.project_no, T4.fund_source ASC, T2.doc_no ASC, T2.doc_pf ASC, T2.acct_dt ASC,
         (CASE WHEN T1.res_type IS NULL OR T1.res_type LIKE '%MAT%' THEN 'MAT'
               WHEN T1.res_type LIKE 'LABOUR%' THEN 'LAB'
               ELSE 'OTHER' END)";

                        using (var cmd = new OracleCommand(sql, conn))
                        {
                            cmd.BindByName = true;
                            cmd.Parameters.Add("costctr", OracleDbType.Varchar2).Value = costCtr;
                            cmd.Parameters.Add("repyear", OracleDbType.Varchar2).Value = year;
                            cmd.Parameters.Add("repmonth", OracleDbType.Varchar2).Value = month;

                            using (var reader = await cmd.ExecuteReaderAsync())
                            {
                                while (await reader.ReadAsync())
                                {
                                    resultList.Add(new MaintenanceWorkInProgressModel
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
                                        FundSource = reader["c10"] == DBNull.Value ? null : reader["c10"].ToString().Trim(),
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
                    Debug.WriteLine($"GetMaintenanceWorkInProgress failed: {ex.Message}");
                    lastException = ex;
                }
            }

            if (lastException != null)
                throw new Exception("All DB connections failed", lastException);

            return resultList;
        }
    }
}
