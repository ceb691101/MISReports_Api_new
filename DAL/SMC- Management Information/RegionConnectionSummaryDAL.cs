using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using Oracle.ManagedDataAccess.Client;
using MISReports_Api.Models.Accounts;

namespace MISReports_Api.DAL
{
    public class RegionConnectionSummaryDAL
    {
        private readonly string _connectionString;

        public RegionConnectionSummaryDAL()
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

        // fromDate / toDate are inclusive.
        public List<RegionConnectionSummaryModel> GetRegionConnectionSummary(string compId, DateTime fromDate, DateTime toDate)
        {
            if (string.IsNullOrWhiteSpace(compId))
                throw new ArgumentException("Region is required.", nameof(compId));

            const string query = @"
SELECT :compid AS c6,
       co.parent_id AS dept_province,
       (SELECT comp_nm FROM glcompm WHERE comp_id = co.comp_id) AS dept_area,
       (de.dept_id || '  -' || de.dept_nm) AS dept_nm,
       b.phase AS c8,
       b.connection_type,
       COUNT(*) AS commited_cost,
       (SELECT comp_nm FROM glcompm WHERE comp_id = :compid) AS cct_name
FROM   SPODRCRD a, WIRING_LAND_DETAIL b, application_reference c, glcompm co, gldeptm de
WHERE  a.PROJECT_NO LIKE '%/SMC/%'
  AND  a.CONNECTED_DATE >= :fromdate
  AND  a.CONNECTED_DATE <  :todateexcl
  AND  TRIM(a.project_no) = TRIM(c.projectno)
  AND  b.dept_id = c.dept_id
  AND  a.dept_id = de.dept_id
  AND  (de.comp_id = co.comp_id OR de.comp_id = co.parent_id OR de.comp_id = co.grp_comp)
  AND  b.application_Id = c.application_Id
  AND  a.dept_id IN (SELECT dept_id FROM gldeptm
                     WHERE comp_id IN (SELECT comp_id FROM glcompm
                                       WHERE comp_id = :compid OR parent_id = :compid OR grp_comp = :compid))
GROUP BY co.parent_id, co.comp_id, de.dept_id, de.dept_nm, b.phase, b.connection_type
ORDER BY 1, 2, 3, 4";

            var result = new List<RegionConnectionSummaryModel>();

            using (var conn = new OracleConnection(_connectionString))
            using (var cmd = new OracleCommand(query, conn))
            {
                cmd.CommandType = CommandType.Text;
                cmd.BindByName = true;
                cmd.Parameters.Add("compid", OracleDbType.Varchar2).Value = compId.Trim();
                cmd.Parameters.Add("fromdate", OracleDbType.Date).Value = fromDate.Date;
                cmd.Parameters.Add("todateexcl", OracleDbType.Date).Value = toDate.Date.AddDays(1);

                conn.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        int ci = r.GetOrdinal("COMMITED_COST");
                        result.Add(new RegionConnectionSummaryModel
                        {
                            CompId = GetString(r, "C6"),
                            DeptProvince = GetString(r, "DEPT_PROVINCE"),
                            DeptArea = GetString(r, "DEPT_AREA"),
                            DeptNm = GetString(r, "DEPT_NM"),
                            Phase = GetString(r, "C8"),
                            ConnectionType = GetString(r, "CONNECTION_TYPE"),
                            CommitedCost = r.IsDBNull(ci) ? (decimal?)null : Convert.ToDecimal(r.GetValue(ci)),
                            CctName = GetString(r, "CCT_NAME")
                        });
                    }
                }
            }

            return result;
        }
    }
}
