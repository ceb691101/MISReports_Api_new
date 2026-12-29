using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using Oracle.ManagedDataAccess.Client;
using MISReports_Api.Models.Accounts;

namespace MISReports_Api.DAL
{
    public class DivisionEnergizedNotAccountOpenedDAL
    {
        private readonly string _connectionString;

        public DivisionEnergizedNotAccountOpenedDAL()
        {
            ConnectionStringSettings settings = ConfigurationManager.ConnectionStrings["HQOracle"];
            if (settings == null || string.IsNullOrWhiteSpace(settings.ConnectionString))
                throw new ConfigurationErrorsException("The 'HQOracle' connection string is missing or empty in Web.config.");
            _connectionString = settings.ConnectionString;
        }

        /// <summary>DD1..DD4 are aliases of DISCO1..DISCO4 (same mapping as the Jasper report).</summary>
        public static string MapCompId(string compId)
        {
            string c = (compId ?? "").Trim().ToUpperInvariant();
            switch (c)
            {
                case "DD1": return "DISCO1";
                case "DD2": return "DISCO2";
                case "DD3": return "DISCO3";
                case "DD4": return "DISCO4";
                default: return (compId ?? "").Trim();
            }
        }

        private static string GetString(OracleDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? null : Convert.ToString(r.GetValue(i)).Trim();
        }

        private static string GetDate(OracleDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            if (r.IsDBNull(i)) return null;
            object v = r.GetValue(i);
            return v is DateTime d ? d.ToString("yyyy-MM-dd") : Convert.ToString(v).Trim();
        }

        // fromDate / toDate are inclusive (energized / connected date).
        public List<DivisionEnergizedNotAccountOpenedModel> GetReport(string compId, DateTime fromDate, DateTime toDate)
        {
            if (string.IsNullOrWhiteSpace(compId))
                throw new ArgumentException("Division is required.", nameof(compId));

            // Scalar sub-queries are wrapped in MAX() so a duplicate PIV / export row cannot raise ORA-01427.
            const string query = @"
SELECT DISTINCT
       (SELECT MAX(comp_nm) FROM glcompm
         WHERE comp_id IN (SELECT CASE WHEN lvl_no = 60 THEN comp_id ELSE parent_id END
                             FROM glcompm
                            WHERE comp_id IN (SELECT comp_id FROM gldeptm WHERE dept_id = a.dept_id))) AS province_name,
       (SELECT MAX(CASE WHEN lvl_no = 60 THEN comp_id ELSE parent_id END)
          FROM glcompm
         WHERE comp_id IN (SELECT comp_id FROM gldeptm WHERE dept_id = a.dept_id)) AS province,
       a.dept_id,
       a.submit_date,
       a.application_id,
       (SELECT MAX(c1.paid_date) FROM piv_detail c1
         WHERE c1.reference_type = 'APP' AND c1.status IN ('C','P')
           AND c1.id_no = a.id_no AND a.application_id = c1.reference_no
           AND c1.dept_id = c.dept_id) AS piv_date1,
       a.application_no,
       (SELECT MAX(c1.paid_date) FROM piv_detail c1
         WHERE c1.reference_type IN ('EST') AND c1.status IN ('C','P')
           AND a.application_no = c1.reference_no) AS piv_date2,
       (SELECT MAX(c1.paid_date) FROM piv_detail c1
         WHERE TRIM(c1.reference_type) IN ('ELN') AND TRIM(c1.status) IN ('C','P')
           AND TRIM(a.application_no) = TRIM(c1.reference_no)
           AND c1.dept_id = d.dept_id) AS piv_date21,
       c.projectno,
       a.is_loan_app,
       d.meter_no_1,
       (SELECT MAX(comp_nm) FROM glcompm WHERE TRIM(comp_id) = :compid) AS comp_name,
       d.connected_date,
       (SELECT MAX(exported_date) FROM spexpjob
         WHERE account_no IS NULL AND project_no = d.project_no) AS sent_for_billing
FROM   applications a, application_reference c, spodrcrd d
WHERE  (d.project_no NOT IN (SELECT project_no FROM spexpjob)
        OR d.project_no IN (SELECT project_no FROM spexpjob WHERE account_no IS NULL))
  AND  d.project_no LIKE '%SMC%'
  AND  a.dept_id = c.dept_id
  AND  a.application_type = 'NC'
  AND  c.application_no = a.application_no
  AND  c.id_no = a.id_no
  AND  TRIM(c.projectno) = TRIM(d.project_no)
  AND  d.connected_date >= :fromdate
  AND  d.connected_date <  :todateexcl
  AND  d.dept_id IN (SELECT dept_id FROM gldeptm
                      WHERE comp_id IN (SELECT comp_id FROM glcompm
                                         WHERE TRIM(comp_id) = :compid OR TRIM(parent_id) = :compid OR TRIM(grp_comp) = :compid))
ORDER BY 2, 3, 5";

            var result = new List<DivisionEnergizedNotAccountOpenedModel>();

            using (var conn = new OracleConnection(_connectionString))
            using (var cmd = new OracleCommand(query, conn))
            {
                cmd.CommandType = CommandType.Text;
                cmd.BindByName = true;
                cmd.Parameters.Add("compid", OracleDbType.Varchar2).Value = MapCompId(compId);
                cmd.Parameters.Add("fromdate", OracleDbType.Date).Value = fromDate.Date;
                cmd.Parameters.Add("todateexcl", OracleDbType.Date).Value = toDate.Date.AddDays(1);

                conn.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        result.Add(new DivisionEnergizedNotAccountOpenedModel
                        {
                            ProvinceName = GetString(r, "PROVINCE_NAME"),
                            Province = GetString(r, "PROVINCE"),
                            DeptId = GetString(r, "DEPT_ID"),
                            SubmitDate = GetDate(r, "SUBMIT_DATE"),
                            ApplicationId = GetString(r, "APPLICATION_ID"),
                            PivDate1 = GetDate(r, "PIV_DATE1"),
                            ApplicationNo = GetString(r, "APPLICATION_NO"),
                            PivDate2 = GetDate(r, "PIV_DATE2"),
                            PivDateLn = GetDate(r, "PIV_DATE21"),
                            ProjectNo = GetString(r, "PROJECTNO"),
                            IsLoanApp = GetString(r, "IS_LOAN_APP"),
                            MeterNo1 = GetString(r, "METER_NO_1"),
                            CompName = GetString(r, "COMP_NAME"),
                            ConnectedDate = GetDate(r, "CONNECTED_DATE"),
                            SentForBilling = GetDate(r, "SENT_FOR_BILLING")
                        });
                    }
                }
            }

            return result;
        }
    }
}
