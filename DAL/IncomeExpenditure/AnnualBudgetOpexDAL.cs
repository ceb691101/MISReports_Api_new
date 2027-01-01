using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using MISReports_Api.Models;

namespace MISReports_Api.DAL
{
    /// <summary>"Annual Budget (OPEX)" — Income &amp; OPEX budget preparation sheet for a cost centre.</summary>
    public class AnnualBudgetOpexDAL
    {
        private readonly string _connectionString;

        public AnnualBudgetOpexDAL()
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

        private static decimal? GetDecimal(OracleDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            if (r.IsDBNull(i)) return null;
            OracleDecimal od = r.GetOracleDecimal(i);
            return OracleDecimal.SetPrecision(od, 28).Value;
        }

        // The four UNION ALL parts are the original Jasper query:
        //   1. accounts with a current-year ledger balance (month 7) and a budget (latest revision)
        //   2. accounts with a current-year ledger balance but no budget
        //   3. every income / expense account with zeros (so the sheet lists all accounts)
        //   4. accounts with a budget but no current-year ledger balance
        // The outer query merges them into one line per account.
        private const string Query = @"
SELECT catflag,
       title_cd,
       account,
       MAX(catname)      AS catname,
       MAX(catcode)      AS catcode,
       SUM(actual_prv)   AS actual_prv,
       SUM(actual)       AS actual,
       SUM(total_budget) AS total_budget,
       MAX(cct_name)     AS cct_name
FROM (
    SELECT C.title_cd, C.ac_cd AS account,
           (SELECT NVL(ROUND(SUM(L1.cl_bal), 2), 0.00) FROM gllegbal L1
             WHERE L1.yr_ind = :repyear - 1 AND L1.dept_id = :costctr
               AND L1.mth_ind = :repmonth AND L1.gl_cd = LM.gl_cd) AS actual_prv,
           NVL(ROUND(SUM(L.cl_bal), 2), 0.00) AS actual,
           SUM(NVL(ROUND(B.bgt_amt, 2), 0.00)) AS total_budget,
           K.ac_nm AS catname,
           (CASE WHEN C.title_cd = 'XP02' THEN 'MATERIAL COST-INCLUDING LICENCEE ADJ.'
                 WHEN C.title_cd = 'IN01' THEN 'TURNOVER INCLUDING LICENCEE ADJ.'
                 ELSE TL.title_nm END) AS catcode,
           SUBSTR(C.title_cd, 1, 1) AS catflag,
           (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS cct_name
      FROM glbgthm B, glacgrpm C, gltitlm TL, glacctm K,
           (glledgrm LM LEFT OUTER JOIN gllegbal L ON LM.gl_cd = L.gl_cd)
     WHERE LM.ac_cd = C.ac_cd AND C.title_cd = TL.title_cd
       AND C.ac_cd = K.ac_cd AND B.bgt_amt IS NOT NULL
       AND L.yr_ind = :repyear
       AND L.dept_id = :costctr
       AND L.mth_ind = 7
       AND L.dept_id = B.dept_id
       AND L.gl_cd = B.gl_cd
       AND L.yr_ind = B.yr_ind
       AND B.rev_no = (SELECT MAX(rev_no) FROM glbgthm
                        WHERE B.dept_id = dept_id AND B.gl_cd = gl_cd AND B.yr_ind = yr_ind)
       AND (C.title_cd LIKE 'XP%' OR C.title_cd LIKE 'IN%')
     GROUP BY C.title_cd, C.ac_cd, K.ac_nm, TL.title_nm, L.mth_ind, LM.gl_cd
    UNION ALL
    SELECT C.title_cd, C.ac_cd AS account,
           (SELECT NVL(ROUND(SUM(L1.cl_bal), 2), 0.00) FROM gllegbal L1
             WHERE L1.yr_ind = :repyear - 1 AND L1.dept_id = :costctr
               AND L1.mth_ind = :repmonth AND L1.gl_cd = LM.gl_cd) AS actual_prv,
           NVL(ROUND(SUM(L.cl_bal), 2), 0.00) AS actual,
           NULL AS total_budget,
           K.ac_nm AS catname,
           (CASE WHEN C.title_cd = 'XP02' THEN 'MATERIAL COST-INCLUDING LICENCEE ADJ.'
                 WHEN C.title_cd = 'IN01' THEN 'TURNOVER INCLUDING LICENCEE ADJ.'
                 ELSE TL.title_nm END) AS catcode,
           SUBSTR(C.title_cd, 1, 1) AS catflag,
           (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS cct_name
      FROM glacgrpm C, gltitlm TL, glacctm K,
           (glledgrm LM LEFT OUTER JOIN gllegbal L ON LM.gl_cd = L.gl_cd)
     WHERE LM.ac_cd = C.ac_cd AND C.title_cd = TL.title_cd
       AND C.ac_cd = K.ac_cd
       AND L.yr_ind = :repyear
       AND L.dept_id = :costctr
       AND L.mth_ind = 7
       AND LM.gl_cd NOT IN (SELECT gl_cd FROM glbgthm WHERE dept_id = :costctr AND yr_ind = :repyear)
       AND (C.title_cd LIKE 'XP%' OR C.title_cd LIKE 'IN%')
     GROUP BY C.title_cd, C.ac_cd, K.ac_nm, TL.title_nm, LM.gl_cd
    UNION ALL
    SELECT C.title_cd, C.ac_cd AS account,
           0.00 AS actual_prv,
           0.00 AS actual,
           NULL AS total_budget,
           K.ac_nm AS catname,
           (CASE WHEN C.title_cd = 'XP02' THEN 'MATERIAL COST-INCLUDING LICENCEE ADJ.'
                 WHEN C.title_cd = 'IN01' THEN 'TURNOVER INCLUDING LICENCEE ADJ.'
                 ELSE TL.title_nm END) AS catcode,
           SUBSTR(C.title_cd, 1, 1) AS catflag,
           (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS cct_name
      FROM glacgrpm C, gltitlm TL, glacctm K
     WHERE C.title_cd = TL.title_cd
       AND C.ac_cd = K.ac_cd
       AND (C.title_cd LIKE 'XP%' OR C.title_cd LIKE 'IN%')
     GROUP BY C.title_cd, C.ac_cd, K.ac_nm, TL.title_nm
    UNION ALL
    SELECT C.title_cd, C.ac_cd AS account,
           0.00 AS actual_prv,
           0.00 AS actual,
           SUM(NVL(ROUND(L.bgt_amt, 2), 0.00)) AS total_budget,
           K.ac_nm AS catname,
           (CASE WHEN C.title_cd = 'XP02' THEN 'MATERIAL COST-INCLUDING LICENCEE ADJ.'
                 WHEN C.title_cd = 'IN01' THEN 'TURNOVER INCLUDING LICENCEE ADJ.'
                 ELSE TL.title_nm END) AS catcode,
           SUBSTR(C.title_cd, 1, 1) AS catflag,
           (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS cct_name
      FROM glacgrpm C, gltitlm TL, glacctm K,
           (glledgrm LM LEFT OUTER JOIN glbgthm L ON LM.gl_cd = L.gl_cd)
     WHERE LM.ac_cd = C.ac_cd AND C.title_cd = TL.title_cd
       AND C.ac_cd = K.ac_cd
       AND L.yr_ind = :repyear
       AND L.dept_id = :costctr
       AND LM.gl_cd NOT IN (SELECT gl_cd FROM gllegbal WHERE dept_id = :costctr AND yr_ind = :repyear)
       AND (C.title_cd LIKE 'XP%' OR C.title_cd LIKE 'IN%')
     GROUP BY C.title_cd, C.ac_cd, K.ac_nm, TL.title_nm, LM.gl_cd
)
GROUP BY catflag, title_cd, account
ORDER BY catflag DESC, title_cd ASC, account";

        public List<AnnualBudgetOpexModel> GetReport(string costCtr, int repYear, int repMonth)
        {
            if (string.IsNullOrWhiteSpace(costCtr))
                throw new ArgumentException("Cost centre is required.", nameof(costCtr));

            var result = new List<AnnualBudgetOpexModel>();

            using (var conn = new OracleConnection(_connectionString))
            using (var cmd = new OracleCommand(Query, conn))
            {
                cmd.CommandType = CommandType.Text;
                cmd.BindByName = true;
                cmd.Parameters.Add("costctr", OracleDbType.Varchar2).Value = costCtr.Trim();
                cmd.Parameters.Add("repyear", OracleDbType.Int32).Value = repYear;
                cmd.Parameters.Add("repmonth", OracleDbType.Int32).Value = repMonth;

                conn.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        result.Add(new AnnualBudgetOpexModel
                        {
                            CatFlag = GetString(r, "CATFLAG"),
                            TitleCd = GetString(r, "TITLE_CD"),
                            CatCode = GetString(r, "CATCODE"),
                            Account = GetString(r, "ACCOUNT"),
                            CatName = GetString(r, "CATNAME"),
                            ActualPrv = GetDecimal(r, "ACTUAL_PRV"),
                            Actual = GetDecimal(r, "ACTUAL"),
                            TotalBudget = GetDecimal(r, "TOTAL_BUDGET"),
                            CctName = GetString(r, "CCT_NAME")
                        });
                    }
                }
            }

            return result;
        }
    }
}
