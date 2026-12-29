using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using Oracle.ManagedDataAccess.Client;
using MISReports_Api.Models.Accounts;

namespace MISReports_Api.DAL
{
    public class AreaSMCProgressDAL
    {
        private readonly string _connectionString;

        public AreaSMCProgressDAL()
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

        private static string GetDate(OracleDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            if (r.IsDBNull(i)) return null;
            object v = r.GetValue(i);
            return v is DateTime d ? d.ToString("yyyy-MM-dd") : Convert.ToString(v).Trim();
        }

        // fromDate / toDate are inclusive (application submit date).
        public List<AreaSMCProgressModel> GetReport(string compId, DateTime fromDate, DateTime toDate)
        {
            if (string.IsNullOrWhiteSpace(compId))
                throw new ArgumentException("Area is required.", nameof(compId));

            // Scalar sub-queries are wrapped in MAX() so a duplicate row cannot raise ORA-01427.
            const string query = @"
SELECT a.dept_id,
       a.application_no,
       (ap.first_name || ' ' || ap.last_name) AS name,
       a.submit_date,
       es.appointment_date,
       c1.approved_date,
       c.confirmed_date AS piv2_confirmed_date,
       l.allocated_date,
       l.finished_date,
       e.projectno,
       (SELECT MAX(t2.etimate_dt) FROM pcesthtt t2
         WHERE TRIM(t2.estimate_no) = TRIM(a.application_no)
           AND a.dept_id = t2.dept_id AND t2.rev_no = 1) AS etimate_dt,
       (SELECT MAX(t2.prj_ass_dt) FROM pcesthmt t2
         WHERE TRIM(t2.project_no) = TRIM(e.projectno)
           AND a.dept_id = t2.dept_id) AS prj_ass_dt,
       (SELECT MAX(connected_date) FROM spodrcrd
         WHERE TRIM(project_no) = TRIM(e.projectno)) AS engized_date,
       (SELECT MAX(comp_nm) FROM glcompm WHERE TRIM(comp_id) = :compid) AS comp_name
FROM   applications a, applicant ap, piv_detail c, spestedy es, approval c1,
       (application_reference e
          LEFT OUTER JOIN spestcnd l ON TRIM(e.projectno) = TRIM(l.project_no))
WHERE  TRIM(a.application_no) = TRIM(c.reference_no)
  AND  a.application_id = e.application_id
  AND  a.id_no = ap.id_no
  AND  a.application_no = es.reference_no
  AND  es.status IN ('E')
  AND  a.dept_id = e.dept_id
  AND  a.dept_id = es.dept_id
  AND  a.dept_id = ap.dept_id
  AND  c.reference_type = 'EST'
  AND  c.status IN ('C', 'P')
  AND  a.dept_id IN (SELECT dept_id FROM gldeptm
                      WHERE comp_id IN (SELECT comp_id FROM glcompm
                                         WHERE TRIM(comp_id) = :compid OR TRIM(parent_id) = :compid))
  AND  a.application_no LIKE '%ENC%'
  AND  c1.reference_no = a.application_no
  AND  c1.to_status = 30
  AND  a.submit_date >= :fromdate
  AND  a.submit_date <  :todateexcl
ORDER BY a.dept_id, a.application_no";

            var result = new List<AreaSMCProgressModel>();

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
                        result.Add(new AreaSMCProgressModel
                        {
                            DeptId = GetString(r, "DEPT_ID"),
                            ApplicationNo = GetString(r, "APPLICATION_NO"),
                            Name = GetString(r, "NAME"),
                            SubmitDate = GetDate(r, "SUBMIT_DATE"),
                            AppointmentDate = GetDate(r, "APPOINTMENT_DATE"),
                            EstimateDate = GetDate(r, "ETIMATE_DT"),
                            ApprovedDate = GetDate(r, "APPROVED_DATE"),
                            PivConfirmedDate = GetDate(r, "PIV2_CONFIRMED_DATE"),
                            AllocatedDate = GetDate(r, "ALLOCATED_DATE"),
                            FinishedDate = GetDate(r, "FINISHED_DATE"),
                            ProjectNo = GetString(r, "PROJECTNO"),
                            PrjAssDate = GetDate(r, "PRJ_ASS_DT"),
                            EnergizedDate = GetDate(r, "ENGIZED_DATE"),
                            CompName = GetString(r, "COMP_NAME")
                        });
                    }
                }
            }

            return result;
        }
    }
}
