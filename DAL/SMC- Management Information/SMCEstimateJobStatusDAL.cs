using System.Configuration;
using MISReports_Api.Models;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace MISReports_Api.DAL
{
    // SMC estimate \ Job status inquiry
    // Part 1: jobs (pcesthmt) - Part 2: estimates not yet jobs (pcesthtt, SMC / CRJ only)
    public class SMCEstimateJobStatusDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private const string Sql = @"
            select a.status,
                   a.fund_id,
                   c.application_id,
                   c.projectno,
                   a.estimate_no,
                   a1s.description as cat_cd,
                   a.std_cost,
                   d.total_cost,
                   (select first_name || ' ' || last_name from applicant where id_no = a1.id_no) as name,
                   (select street_address || ' ' || suburb || ' ' || city from applicant where id_no = a1.id_no) as address,
                   (case when a.status = 75 then 'Modified'
                         when a.status = 1  then 'Job On Going-(New)'
                         when a.status = 3  then 'Job Hard Closed'
                         when a.status = 4  then 'Job Soft Closed'
                         when a.status = 5  then 'Job Revised'
                         when a.status = 6  then 'Job Exported'
                         when a.status = 22 then 'Job Posted'
                         when a.status = 41 then 'Job Rejected'
                         when a.status = 55 then 'Job To be Approved by ES'
                         when a.status = 56 then 'Job To be Approved by EA'
                         when a.status = 57 then 'Job To be Approved by EE'
                         when a.status = 58 then 'Job To be Approved by DGM'
                         when a.status = 59 then 'Job To be Approved by AGM'
                         when a.status = 60 then 'Job Approved'
                         when a.status = 61 then 'Job To be Approved by CE'
                         else null end) as tran_status,
                   (select dept_nm from gldeptm where dept_id = :costctr) as cct_name
              from pcesthmt a, applications a1, application_reference c, speststd d, applicationsubtypes a1s
             where a.dept_id = :costctr
               and trim(a.estimate_no) = trim(d.estimate_no)
               and a.etimate_dt >= :fromDate
               and a.etimate_dt <= :toDate
               and a.status in (1,5,55,56,57,60,61,58,59,41,4,6,3,75)
               and trim(c.application_no) = trim(a1.application_no)
               and a1.application_sub_type = a1s.appsubtype
               and a1s.appsubtype in ('PM','NM','NP','BM','BP','BA','NA','AC','PC','NT','PP','PB','PN')
               and trim(c.id_no) = trim(a1.id_no)
               and trim(a.estimate_no) = trim(c.application_no)
               and trim(a1.dept_id) = trim(c.dept_id)
               and trim(a.dept_id) = trim(c.dept_id)
             group by a.status, a.fund_id, a.estimate_no, a.cat_cd, a.std_cost, d.total_cost,
                      a1.id_no, c.application_id, c.projectno, a1s.description

            union all

            select a.status,
                   a.fund_id,
                   c.application_id,
                   c.projectno,
                   a.estimate_no,
                   a1s.description as cat_cd,
                   a.std_cost,
                   d.total_cost,
                   (select first_name || ' ' || last_name from applicant where id_no = a1.id_no) as name,
                   (select street_address || ' ' || suburb || ' ' || city from applicant where id_no = a1.id_no) as address,
                   (case when a.status = 75 then 'Modified'
                         when a.status = 44 then 'Estimate To be Approved by ES'
                         when a.status = 45 then 'Estimate To be Approved by EA'
                         when a.status = 46 then 'Estimate To be Approved by EE'
                         when a.status = 47 then 'Estimate To be Approved by CE'
                         when a.status = 48 then 'Estimate To be Approved by DGM'
                         when a.status = 49 then 'Estimate To be Approved by AGM'
                         when a.status = 31 then 'Estimate Rejected'
                         when a.status = 30 then 'Estimate Approved'
                         when a.status = 33 then 'Job No to be created'
                         when a.status = 22 then 'Contractor to be Allocated'
                         else null end) as tran_status,
                   (select dept_nm from gldeptm where dept_id = :costctr) as cct_name
              from pcesthtt a, applications a1, application_reference c, speststd d, applicationsubtypes a1s
             where a.dept_id = :costctr
               and trim(a.estimate_no) = trim(d.estimate_no)
               and a.etimate_dt >= :fromDate
               and a.etimate_dt <= :toDate
               and a.status in (75,23,44,46,47,48,49,31,30,33,22)
               and trim(c.application_no) = trim(a1.application_no)
               and a1.application_sub_type = a1s.appsubtype
               and a1s.appsubtype in ('PM','NM','NP','BM','BP','BA','NA','AC','PC','NT','PP','PB','PN')
               and trim(c.id_no) = trim(a1.id_no)
               and trim(a.estimate_no) = trim(c.application_no)
               and trim(a1.dept_id) = trim(c.dept_id)
               and trim(a.dept_id) = trim(c.dept_id)
               and a.cat_cd in ('SMC', 'CRJ')
             group by a.cat_cd, a.status, a.fund_id, a.estimate_no, a.std_cost, d.total_cost,
                      a1.id_no, c.application_id, c.projectno, a1s.description
             order by 6, 1, 3";

        public async Task<List<SMCEstimateJobStatusModel>> GetEstimateJobStatus(
            string costctr, DateTime fromDate, DateTime toDate)
        {
            var list = new List<SMCEstimateJobStatusModel>();
            costctr = costctr?.Trim();

            Debug.WriteLine($"GetEstimateJobStatus started: costctr={costctr}, from={fromDate:yyyy/MM/dd}, to={toDate:yyyy/MM/dd}");

            try
            {
                string connectionString = ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;
                if (string.IsNullOrEmpty(connectionString))
                    throw new Exception("Connection string HQOracle is null or empty");

                using (var conn = new OracleConnection(connectionString))
                {
                    await conn.OpenAsync();

                    using (var cmd = new OracleCommand(Sql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.CommandTimeout = 180; // 3 minutes timeout
                        cmd.Parameters.Add("costctr", OracleDbType.Varchar2).Value = costctr;
                        cmd.Parameters.Add("fromDate", OracleDbType.Date).Value = fromDate.Date;
                        cmd.Parameters.Add("toDate", OracleDbType.Date).Value = toDate.Date;

                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            while (await reader.ReadAsync())
                            {
                                int status = SafeGetInt(reader, "status");
                                list.Add(new SMCEstimateJobStatusModel
                                {
                                    Status = status,
                                    // A status in the filter list with no description (e.g. 23) is still shown
                                    TranStatus = SafeGetString(reader, "tran_status") ?? $"Status {status}",
                                    ApplicationSubType = SafeGetString(reader, "cat_cd")?.Trim(),
                                    FundId = SafeGetString(reader, "fund_id")?.Trim(),
                                    ApplicationId = SafeGetString(reader, "application_id")?.Trim(),
                                    EstimateNo = SafeGetString(reader, "estimate_no")?.Trim(),
                                    ProjectNo = SafeGetString(reader, "projectno")?.Trim(),
                                    DetailCost = SafeGetDecimal(reader, "total_cost"),
                                    StandardCost = SafeGetDecimal(reader, "std_cost"),
                                    Name = SafeGetString(reader, "name")?.Trim(),
                                    Address = SafeGetString(reader, "address")?.Trim(),
                                    CctName = SafeGetString(reader, "cct_name")?.Trim()
                                });
                            }
                        }
                    }
                }

                Debug.WriteLine($"GetEstimateJobStatus completed. Records: {list.Count}");
                return list;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetEstimateJobStatus failed (exception rethrown). costctr={costctr}, fromDate={fromDate}, toDate={toDate}",
                    costctr, fromDate, toDate);
                throw new Exception($"Database operation failed: {ex.Message}", ex);
            }
        }

        // Helper methods for safe data conversion
        private string SafeGetString(OracleDataReader reader, string columnName)
        {
            try
            {
                int ordinal = reader.GetOrdinal(columnName);
                return reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal).ToString();
            }
            catch
            {
                return null;
            }
        }

        private int SafeGetInt(OracleDataReader reader, string columnName)
        {
            try
            {
                int ordinal = reader.GetOrdinal(columnName);
                return reader.IsDBNull(ordinal) ? 0 : Convert.ToInt32(reader.GetValue(ordinal));
            }
            catch
            {
                return 0;
            }
        }

        private decimal? SafeGetDecimal(OracleDataReader reader, string columnName)
        {
            try
            {
                int ordinal = reader.GetOrdinal(columnName);
                return reader.IsDBNull(ordinal) ? (decimal?)null : Convert.ToDecimal(reader.GetValue(ordinal));
            }
            catch
            {
                return null;
            }
        }
    }
}
