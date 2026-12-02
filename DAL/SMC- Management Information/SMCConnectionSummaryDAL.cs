using MISReports_Api.Models.SMC__Management_Information;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Globalization;
using System.Threading.Tasks;

namespace MISReports_Api.DAL.SMC__Management_Information
{
    public class SMCConnectionSummaryDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        public async Task<List<SMCConnectionSummaryModel>> GetSMCConnectionSummary(
            DateTime fromDate,
            DateTime toDate)
        {
            if (toDate.Date < fromDate.Date)
            {
                throw new ArgumentException("To date cannot be earlier than from date.", nameof(toDate));
            }

            if (string.IsNullOrWhiteSpace(_connectionString))
            {
                throw new InvalidOperationException("HQOracle connection string is missing.");
            }

            string formattedFromDate = fromDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            string formattedToDate = toDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            var result = new List<SMCConnectionSummaryModel>();

            const string sql = @"
                SELECT DEPT_REGION,
                       DEPT_PROVINCE,
                       DEPT_AREA,
                       tariff_code,
                       SUM(No_of_applications) AS No_of_applications,
                       SUM(No_of_connections) AS No_of_connections
                  FROM (
                        SELECT g.DEPT_REGION,
                               g.DEPT_PROVINCE,
                               g.DEPT_AREA,
                               b.tariff_code,
                               COUNT(*) AS No_of_applications,
                               0 AS No_of_connections
                          FROM applications a,
                               gldeptin g,
                               WIRING_LAND_DETAIL b
                         WHERE a.application_Id LIKE '%/ANC/%'
                           AND a.ADD_DATE >= TO_DATE(:fromDate, 'yyyy/mm/dd')
                           AND a.ADD_DATE <= TO_DATE(:toDate, 'yyyy/mm/dd')
                           AND a.application_Id = b.application_Id
                           AND a.dept_id = b.dept_id
                           AND a.dept_id = g.dept_id
                         GROUP BY g.DEPT_REGION,
                                  g.DEPT_PROVINCE,
                                  g.DEPT_AREA,
                                  b.tariff_code
                        UNION ALL
                        SELECT g.DEPT_REGION,
                               g.DEPT_PROVINCE,
                               g.DEPT_AREA,
                               b.tariff_code,
                               0 AS No_of_applications,
                               COUNT(*) AS No_of_connections
                          FROM SPODRCRD a,
                               gldeptin g,
                               WIRING_LAND_DETAIL b,
                               application_reference c
                         WHERE a.PROJECT_NO LIKE '%/SMC/%'
                           AND a.CONNECTED_DATE >= TO_DATE(:fromDate, 'yyyy/mm/dd')
                           AND a.CONNECTED_DATE <= TO_DATE(:toDate, 'yyyy/mm/dd')
                           AND a.dept_id = g.dept_id
                           AND TRIM(a.project_no) = TRIM(c.projectno)
                           AND b.dept_id = c.dept_id
                           AND b.application_Id = c.application_Id
                         GROUP BY g.DEPT_REGION,
                                  g.DEPT_PROVINCE,
                                  g.DEPT_AREA,
                                  b.tariff_code
                       )
                 GROUP BY DEPT_REGION,
                          DEPT_PROVINCE,
                          DEPT_AREA,
                          tariff_code
                 ORDER BY 1, 2, 3, 4";

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.CommandTimeout = 180;
                    cmd.Parameters.Add(new OracleParameter("fromDate", OracleDbType.Varchar2) { Value = formattedFromDate });
                    cmd.Parameters.Add(new OracleParameter("toDate", OracleDbType.Varchar2) { Value = formattedToDate });

                    await conn.OpenAsync();

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            result.Add(new SMCConnectionSummaryModel
                            {
                                DeptRegion = SafeGetString(reader, "DEPT_REGION"),
                                DeptProvince = SafeGetString(reader, "DEPT_PROVINCE"),
                                DeptArea = SafeGetString(reader, "DEPT_AREA"),
                                TariffCode = SafeGetString(reader, "tariff_code"),
                                NoOfApplications = SafeGetInt(reader, "No_of_applications"),
                                NoOfConnections = SafeGetInt(reader, "No_of_connections")
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                logger.Error(
                    ex,
                    "GetSMCConnectionSummary failed. fromDate={fromDate}, toDate={toDate}",
                    formattedFromDate,
                    formattedToDate);
                throw;
            }

            return result;
        }

        private static string SafeGetString(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal).Trim();
        }

        private static int SafeGetInt(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal)) return 0;

            return Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);
        }
    }
}
