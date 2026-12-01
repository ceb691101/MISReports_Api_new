using MISReports_Api.Models;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Threading.Tasks;

namespace MISReports_Api.DAL
{
    public class WorkInProgressMaintenanceRepository
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        public async Task<List<WorkInProgressMaintenanceModel>> GetWorkInProgressMaintenance(string costctr)
        {
            if (string.IsNullOrWhiteSpace(costctr))
            {
                throw new ArgumentException("Cost center is required.", nameof(costctr));
            }

            if (string.IsNullOrWhiteSpace(_connectionString))
            {
                throw new InvalidOperationException("HQOracle connection string is missing.");
            }

            string trimmedCostCenter = costctr.Trim();
            var result = new List<WorkInProgressMaintenanceModel>();

            const string sql = @"
                SELECT (TO_CHAR(T2.prj_ass_dt, 'YYYY')) AS c6,
                       T2.project_no,
                       T2.cat_cd,
                       T2.fund_source,
                       T3.wip_yr,
                       T3.wip_mth,
                       (CASE
                           WHEN T2.status = 1 THEN 'Open'
                           WHEN T2.status = 3 THEN 'Closed'
                           WHEN T2.Status = 6 THEN 'TO BE APPROVED (CONSTRUCTION REVISED JOBS)'
                           WHEN T2.Status IN (5, 7) THEN 'UNDER-REVISION'
                           WHEN T2.Status IN (4) THEN 'SOFT-CLOSE'
                           WHEN T2.Status IN (0) THEN 'CANCEL'
                           WHEN T2.Status = 19 THEN 'EXISTING JOB ENTRY'
                           WHEN T2.Status = 22 THEN 'TO BE ALLOCATED TO CONTRACTOR'
                           WHEN T2.Status IN (55, 56, 57, 58, 59, 61) THEN 'TO BE APPROVED (DEPOT REVISED JOBS)'
                           WHEN T2.Status IN (60) THEN 'REVISED JOB APPROVED.CONSUMER SHOULD BE PAY EXTRA AMOUNT'
                           ELSE 'UNKNOWN'
                        END) AS status,
                       (SELECT allocated_to
                          FROM spestedy_cons
                         WHERE TRIM(westimate_no) = TRIM(T1.estimate_no)
                           AND status = 'E'
                           AND ROWNUM = 1) AS ES,
                       CASE
                           WHEN T1.res_type LIKE 'MAT%' THEN 'MAT'
                           WHEN T1.res_type LIKE 'LAB%' THEN 'LAB'
                           ELSE 'OTH'
                       END AS c8,
                       SUM(T1.commited_cost) AS commited_cost,
                       (SELECT dept_nm
                          FROM gldeptm
                         WHERE TRIM(dept_id) = TRIM(:costctr)
                           AND ROWNUM = 1) AS CCT_NAME
                  FROM pcesthmt T2,
                       pcestdmt T1,
                       (pcesthmt T4
                        LEFT OUTER JOIN pcwiph T3
                          ON T4.project_no = T3.project_no
                         AND T4.fund_id = T3.fund_id)
                 WHERE T2.estimate_no = T1.estimate_no
                   AND T2.dept_id = T1.dept_id
                   AND T4.estimate_no = T1.estimate_no
                   AND T4.rev_no = T1.rev_no
                   AND T4.dept_id = T1.dept_id
                   AND (T2.cat_cd LIKE 'MAIN%'
                        OR T2.cat_cd LIKE 'MTN%'
                        OR T2.cat_cd IN ('MTN', 'MNT', 'PSF', 'AMU', 'EMU', 'FSM', 'MAINT', 'MTN_TL', 'MDR'))
                   AND TRIM(T2.dept_id) = TRIM(:costctr)
                   AND T2.status <> 3
                 GROUP BY (TO_CHAR(T2.prj_ass_dt, 'YYYY')),
                          T2.project_no,
                          T2.cat_cd,
                          T2.fund_source,
                          T3.wip_yr,
                          T3.wip_mth,
                          T1.res_type,
                          T1.commited_cost,
                          T2.Status,
                          T1.estimate_no
                 ORDER BY (TO_CHAR(T2.prj_ass_dt, 'YYYY')) DESC, 6";

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.CommandTimeout = 180;
                    cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = trimmedCostCenter });

                    await conn.OpenAsync();

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            result.Add(new WorkInProgressMaintenanceModel
                            {
                                AssignmentYear = SafeGetString(reader, "c6"),
                                ProjectNo = SafeGetString(reader, "project_no"),
                                CategoryCode = SafeGetString(reader, "cat_cd"),
                                FundSource = SafeGetString(reader, "fund_source"),
                                WipYear = SafeGetNullableInt(reader, "wip_yr"),
                                WipMonth = SafeGetNullableInt(reader, "wip_mth"),
                                Status = SafeGetString(reader, "status"),
                                ES = SafeGetString(reader, "ES"),
                                ResourceType = SafeGetString(reader, "c8"),
                                CommittedCost = SafeGetDecimal(reader, "commited_cost"),
                                CctName = SafeGetString(reader, "CCT_NAME")
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetWorkInProgressMaintenance failed. costctr={costctr}", trimmedCostCenter);
                throw;
            }

            return result;
        }

        private static string SafeGetString(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal).Trim();
        }

        private static int? SafeGetNullableInt(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal)) return null;

            object value = reader.GetValue(ordinal);
            return Convert.ToInt32(value);
        }

        private static decimal SafeGetDecimal(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal)) return 0m;

            OracleDecimal od = reader.GetOracleDecimal(ordinal);
            try
            {
                od = OracleDecimal.SetPrecision(od, 28);
                return od.Value;
            }
            catch (OverflowException)
            {
                return (decimal)(double)od;
            }
        }
    }
}
