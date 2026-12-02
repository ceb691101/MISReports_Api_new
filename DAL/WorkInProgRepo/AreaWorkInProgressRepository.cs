using System.Configuration;
using MISReports_Api.Models;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace MISReports_Api.DAL
{
    public class AreaWorkInProgressRepository
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        // Work In Progress As At Now - Area
        // Returns one row per project with LAB / MAT / OTH committed cost pivoted into columns.
        public async Task<List<AreaWorkInProgressModel>> GetAreaWorkInProgress(string compId)
        {
            var list = new List<AreaWorkInProgressModel>();
            compId = compId?.Trim().ToUpper();

            Debug.WriteLine($"GetAreaWorkInProgress started for compId: {compId}");

            try
            {
                string connectionString = ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;
                if (string.IsNullOrEmpty(connectionString))
                    throw new Exception("Connection string HQOracle is null or empty");

                using (var conn = new OracleConnection(connectionString))
                {
                    await conn.OpenAsync();

                    string sql = @"
                        select T2.dept_id,
                               TO_CHAR(T2.prj_ass_dt, 'YYYY') as prj_year,
                               T2.project_no,
                               T2.cat_cd,
                               T2.fund_source,
                               NVL(T3.wip_yr, 0)  as wip_yr,
                               NVL(T3.wip_mth, 0) as wip_mth,
                               (case
                                   when T2.status = 1 then 'Open'
                                   when T2.status = 3 then 'Closed'
                                   when T2.status = 6 then 'TO BE APPROVED (CONSTRUCTION REVISED JOBS)'
                                   when T2.status in (5, 7) then 'UNDER-REVISION'
                                   when T2.status in (4) then 'SOFT-CLOSE'
                                   when T2.status = 19 then 'EXISTING JOB ENTRY'
                                   when T2.status = 22 then 'TO BE ALLOCATED TO CONTRACTOR'
                                   when T2.status = 41 then 'REJECTED JOB'
                                   when T2.status in (55,56,57,58,59,61) then 'TO BE APPROVED (DEPOT REVISED JOBS)'
                                   when T2.status in (60) then 'REVISED JOB APPROVED.CONSUMER SHOULD BE PAY EXTRA AMOUNT'
                                   else 'UNKNOWN'
                                end) as status,
                               SUM(case when T1.res_type like 'LAB%' then NVL(T1.commited_cost, 0) else 0 end) as lab_cost,
                               SUM(case when T1.res_type like 'MAT%' then NVL(T1.commited_cost, 0) else 0 end) as mat_cost,
                               SUM(case when T1.res_type like 'LAB%' or T1.res_type like 'MAT%' then 0
                                        else NVL(T1.commited_cost, 0) end) as oth_cost,
                               SUM(NVL(T1.commited_cost, 0)) as total_cost,
                               (select comp_nm from glcompm where comp_id = :compId) as area_name
                          from pcesthmt T2
                          join pcestdmt T1
                            on T2.estimate_no = T1.estimate_no
                           and T2.dept_id = T1.dept_id
                          left outer join pcwiph T3
                            on T2.project_no = T3.project_no
                           and T2.fund_id = T3.fund_id
                         where trim(T2.cat_cd) not in ('MTN','MAIN','BDJ','7840','LSF','MAINTENANCE','AMU','MNT','PSF','EMU','FSM','MDR')
                           and T2.dept_id in (select dept_id
                                                from gldeptm
                                               where comp_id in (select comp_id
                                                                   from glcompm
                                                                  where comp_id = :compId or parent_id = :compId))
                           and T2.status <> 3
                         group by T2.dept_id, TO_CHAR(T2.prj_ass_dt, 'YYYY'), T2.project_no, T2.cat_cd,
                                  T2.fund_source, T3.wip_yr, T3.wip_mth, T2.status
                         order by T2.dept_id, prj_year desc, T2.project_no";

                    using (var cmd = new OracleCommand(sql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.CommandTimeout = 180; // 3 minutes timeout
                        cmd.Parameters.Add("compId", OracleDbType.Varchar2).Value = compId;

                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            while (await reader.ReadAsync())
                            {
                                list.Add(new AreaWorkInProgressModel
                                {
                                    DeptId = SafeGetString(reader, "dept_id")?.Trim(),
                                    AssignmentYear = SafeGetString(reader, "prj_year"),
                                    ProjectNo = SafeGetString(reader, "project_no")?.Trim(),
                                    CategoryCode = SafeGetString(reader, "cat_cd")?.Trim(),
                                    FundSource = SafeGetString(reader, "fund_source")?.Trim(),
                                    WipYear = SafeGetInt(reader, "wip_yr"),
                                    WipMonth = SafeGetInt(reader, "wip_mth"),
                                    Status = SafeGetString(reader, "status"),
                                    LabourCost = SafeGetDecimal(reader, "lab_cost"),
                                    MaterialCost = SafeGetDecimal(reader, "mat_cost"),
                                    OtherCost = SafeGetDecimal(reader, "oth_cost"),
                                    TotalCost = SafeGetDecimal(reader, "total_cost"),
                                    AreaName = SafeGetString(reader, "area_name")?.Trim()
                                });
                            }
                        }
                    }
                }

                Debug.WriteLine($"GetAreaWorkInProgress completed. Records: {list.Count}");
                return list;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetAreaWorkInProgress failed (exception rethrown). compId={compId}", compId);
                throw new Exception($"Database operation failed: {ex.Message}", ex);
            }
        }

        // Grand totals for the LAB / MAT / OTH / Total columns
        public AreaWorkInProgressTotalsModel CalculateTotals(List<AreaWorkInProgressModel> rows)
        {
            rows = rows ?? new List<AreaWorkInProgressModel>();
            return new AreaWorkInProgressTotalsModel
            {
                LabourCost = rows.Sum(r => r.LabourCost),
                MaterialCost = rows.Sum(r => r.MaterialCost),
                OtherCost = rows.Sum(r => r.OtherCost),
                TotalCost = rows.Sum(r => r.TotalCost)
            };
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

        private decimal SafeGetDecimal(OracleDataReader reader, string columnName)
        {
            try
            {
                int ordinal = reader.GetOrdinal(columnName);
                return reader.IsDBNull(ordinal) ? 0m : Convert.ToDecimal(reader.GetValue(ordinal));
            }
            catch
            {
                return 0m;
            }
        }
    }
}
