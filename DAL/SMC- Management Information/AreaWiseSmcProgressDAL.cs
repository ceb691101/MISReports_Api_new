using MISReports_Api.Models.SMC__Management_Information;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Threading.Tasks;

namespace MISReports_Api.DAL.SMC__Management_Information
{
    public class AreaWiseSmcProgressDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        public async Task<List<AreaWiseSmcProgressModel>> GetReportAsync(string compId, string fromDate, string toDate)
        {
            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            const string query = @"
SELECT
    a.dept_id,
    a.application_no,
    (ap.first_name || ' ' || ap.last_name) AS Name,
    a.submit_date,
    es.APPOINTMENT_DATE,
    c1.APPROVED_DATE AS APPROVED_DATE,
    c.confirmed_date AS piv2_confirmed_date,
    L.allocated_date,
    L.FINISHED_DATE,
    e.projectno,
    (SELECT MAX(t2.etimate_dt)
     FROM pcesthtt T2
     WHERE TRIM(T2.estimate_no) = TRIM(a.application_no)
       AND a.dept_id = t2.dept_id
       AND t2.rev_no = 1) AS etimate_dt,
    (SELECT MAX(t2.prj_ass_dt)
     FROM pcesthmt T2
     WHERE TRIM(T2.project_no) = TRIM(e.projectno)
       AND a.dept_id = t2.dept_id) AS prj_ass_dt,
    (SELECT MAX(CONNECTED_DATE)
     FROM spodrcrd
     WHERE TRIM(PROJECT_NO) = TRIM(e.projectNo)) AS Engized_date,
    (SELECT MAX(comp_nm)
     FROM glcompm
     WHERE TRIM(comp_id) = TRIM(:compId)) AS comp_name
FROM
    applications a,
    applicant ap,
    piv_detail c,
    SPESTEDY es,
    approval c1,
    (application_reference e
        LEFT OUTER JOIN spestcnd L ON TRIM(e.projectno) = TRIM(L.project_no))
WHERE
    TRIM(a.application_no) = TRIM(c.reference_no)
    AND a.application_id = e.application_id
    AND a.id_no = ap.id_no
    AND a.application_no = es.reference_no
    AND es.status IN ('E')
    AND a.dept_id = e.dept_id
    AND a.dept_id = es.dept_id
    AND a.dept_id = ap.dept_id
    AND c.reference_type = 'EST'
    AND c.status IN ('C', 'P')
    AND a.dept_id IN (
        SELECT dept_id
        FROM gldeptm
        WHERE comp_id IN (
            SELECT comp_id
            FROM glcompm
            WHERE TRIM(comp_id) = TRIM(:compId) OR TRIM(parent_id) = TRIM(:compId)
        )
    )
    AND a.application_No LIKE '%ENC%'
    AND c1.reference_no = a.application_No
    AND c1.TO_STATUS = 30
    AND a.submit_date >= TO_DATE(:fromDate, 'yyyy/mm/dd')
    AND a.submit_date <= TO_DATE(:toDate, 'yyyy/mm/dd')
ORDER BY a.dept_id, a.application_no";

            var result = new List<AreaWiseSmcProgressModel>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(query, conn))
                {
                    cmd.BindByName = true;
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandTimeout = 120;

                    cmd.Parameters.Add("compId", OracleDbType.Varchar2).Value = compId.Trim();
                    cmd.Parameters.Add("fromDate", OracleDbType.Varchar2).Value = fromDate;
                    cmd.Parameters.Add("toDate", OracleDbType.Varchar2).Value = toDate;

                    await conn.OpenAsync();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            result.Add(new AreaWiseSmcProgressModel
                            {
                                DeptId = GetString(reader, "dept_id"),
                                ApplicationNo = GetString(reader, "application_no"),
                                Name = GetString(reader, "Name"),
                                SubmitDate = GetNullableDateTime(reader, "submit_date"),
                                AppointmentDate = GetNullableDateTime(reader, "APPOINTMENT_DATE"),
                                EtimateDt = GetNullableDateTime(reader, "etimate_dt"),
                                ApprovedDate = GetNullableDateTime(reader, "APPROVED_DATE"),
                                Piv2ConfirmedDate = GetNullableDateTime(reader, "piv2_confirmed_date"),
                                AllocatedDate = GetNullableDateTime(reader, "allocated_date"),
                                FinishedDate = GetNullableDateTime(reader, "FINISHED_DATE"),
                                ProjectNo = GetString(reader, "projectno"),
                                PrjAssDt = GetNullableDateTime(reader, "prj_ass_dt"),
                                EngizedDate = GetNullableDateTime(reader, "Engized_date"),
                                CompName = GetString(reader, "comp_name")
                            });
                        }
                    }
                }

                return result;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "AreaWiseSmcProgressDAL.GetReportAsync failed for compId={CompId}, fromDate={FromDate}, toDate={ToDate}",
                    compId, fromDate, toDate);
                throw new Exception($"Failed to retrieve Area wise SMC Progress Report: {ex.Message}", ex);
            }
        }

        private static string GetString(IDataRecord reader, string columnName)
        {
            int idx = reader.GetOrdinal(columnName);
            return reader.IsDBNull(idx) ? null : reader.GetValue(idx)?.ToString()?.Trim();
        }

        private static DateTime? GetNullableDateTime(IDataRecord reader, string columnName)
        {
            int idx = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(idx)) return null;
            return Convert.ToDateTime(reader.GetValue(idx));
        }
    }
}
