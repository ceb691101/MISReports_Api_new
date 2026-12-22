using MISReports_Api.Models.WorkInProgress;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Threading.Tasks;

namespace MISReports_Api.DAL.WorkInProgRepo
{
    public class WipBothCloseOngoingDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        private const string Sql = @"
            SELECT T2.prj_ass_dt AS c6,
                   T2.project_no,
                   (CASE
                        WHEN T2.status = 1 THEN 'Open'
                        WHEN T2.status = 3 THEN 'Closed  - ' || TO_CHAR(T2.conf_dt, 'yyyy/mm/dd')
                        WHEN T2.Status = 6 THEN 'TO BE APPROVED (CONSTRUCTION REVISED JOBS)'
                        WHEN T2.Status IN (5, 7) THEN 'UNDER-REVISION'
                        WHEN T2.Status IN (4) THEN 'SOFT-CLOSE'
                        WHEN T2.Status = 19 THEN 'EXISTING JOB ENTRY'
                        WHEN T2.Status = 22 THEN 'TO BE ALLOCATED TO CONTRACTOR'
                        WHEN T2.Status IN (55, 56, 57, 58, 59, 61) THEN 'TO BE APPROVED (DEPOT REVISED JOBS)'
                        WHEN T2.Status IN (60) THEN 'REVISED JOB APPROVED.CONSUMER SHOULD BE PAY EXTRA AMOUNT'
                        ELSE 'UNKNOWN'
                    END) AS status,
                   CASE
                       WHEN T1.res_type LIKE 'MAT%' THEN 'MAT'
                       WHEN T1.res_type LIKE 'LAB%' THEN 'LAB'
                       ELSE T1.res_type
                   END AS c8,
                   SUM(T1.commited_cost) AS commited_cost,
                   (SELECT MAX(dept_nm) FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS CCT_NAME
              FROM pcesthmt T2,
                   pcestdmt T1
             WHERE T2.estimate_no = T1.estimate_no
               AND T2.dept_id = T1.dept_id
               AND TRIM(T2.dept_id) = TRIM(:costctr)
               AND TO_CHAR(T2.prj_ass_dt, 'YYYY') = :repyear
             GROUP BY T2.prj_ass_dt,
                      T2.project_no,
                      CASE
                          WHEN T1.res_type LIKE 'MAT%' THEN 'MAT'
                          WHEN T1.res_type LIKE 'LAB%' THEN 'LAB'
                          ELSE T1.res_type
                      END,
                      T2.status,
                      T2.conf_dt
             ORDER BY T2.prj_ass_dt, T2.project_no, c8";

        public async Task<List<WipBothCloseOngoingModel>> GetWipBothCloseOngoing(string costctr, string repyear)
        {
            if (string.IsNullOrWhiteSpace(costctr))
                throw new ArgumentException("Cost center is required.", nameof(costctr));

            if (string.IsNullOrWhiteSpace(repyear))
                throw new ArgumentException("Year is required.", nameof(repyear));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            var list = new List<WipBothCloseOngoingModel>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(Sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.CommandTimeout = 180;
                    cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = costctr.Trim() });
                    cmd.Parameters.Add(new OracleParameter("repyear", OracleDbType.Varchar2) { Value = repyear.Trim() });

                    await conn.OpenAsync();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            list.Add(new WipBothCloseOngoingModel
                            {
                                PrjAssDt = SafeGetDateTime(reader, "c6"),
                                ProjectNo = SafeGetString(reader, "project_no"),
                                Status = SafeGetString(reader, "status"),
                                ResourceType = SafeGetString(reader, "c8"),
                                CommitedCost = SafeGetDecimal(reader, "commited_cost"),
                                CctName = SafeGetString(reader, "CCT_NAME")
                            });
                        }
                    }
                }

                return list;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetWipBothCloseOngoing failed for costctr={costctr}, repyear={repyear}", costctr, repyear);
                throw new Exception($"Database operation failed: {ex.Message}", ex);
            }
        }

        private static string SafeGetString(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;

            return reader.GetValue(ordinal)?.ToString()?.Trim();
        }

        private static DateTime? SafeGetDateTime(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;

            return reader.GetDateTime(ordinal);
        }

        private static decimal? SafeGetDecimal(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;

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
