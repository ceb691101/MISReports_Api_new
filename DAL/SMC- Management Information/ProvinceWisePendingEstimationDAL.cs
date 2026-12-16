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
    public class ProvinceWisePendingEstimationDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        public async Task<List<Dictionary<string, object>>> GetApplicationTypes()
        {
            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            const string query = "SELECT * FROM APPLICATIONTYPES WHERE TRIM(sys_type) = 'SMC' ORDER BY 1";
            var result = new List<Dictionary<string, object>>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(query, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.CommandTimeout = 60;

                    await conn.OpenAsync();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            var row = new Dictionary<string, object>();
                            for (int i = 0; i < reader.FieldCount; i++)
                            {
                                string colName = reader.GetName(i);
                                object val = reader.IsDBNull(i) ? null : reader.GetValue(i);
                                row[colName] = val;
                            }
                            result.Add(row);
                        }
                    }
                }

                return result;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetApplicationTypes failed");
                throw new Exception($"Failed to retrieve application types: {ex.Message}", ex);
            }
        }

        public async Task<List<ProvinceWisePendingEstimationModel>> GetProvinceWisePendingEstimation(
            string compId,
            DateTime fromDate,
            DateTime toDate,
            string appType)
        {
            if (string.IsNullOrWhiteSpace(compId))
                throw new ArgumentException("Province / Company ID is required.", nameof(compId));

            if (toDate.Date < fromDate.Date)
                throw new ArgumentException("To date cannot be earlier than from date.", nameof(toDate));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            string trimmedCompId = compId.Trim();
            string trimmedAppType = string.IsNullOrWhiteSpace(appType) ? null : appType.Trim();
            string formattedFromDate = fromDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            string formattedToDate = toDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);

            string appTypeFilter = trimmedAppType == null
                ? "1 = 1"
                : "TRIM(a.application_type) = TRIM(:apptype)";

            string sql = $@"
                SELECT a.dept_id,
                       a.application_type,
                       (SELECT DISTINCT Description
                          FROM applicationsubtypes
                         WHERE AppSUBTYPE = a.application_sub_type) AS application_sub_type,
                       a.application_no,
                       a.application_id,
                       (b.first_name || ' ' || b.last_name) AS name,
                       (b.street_address || ' ' || b.suburb || ' ' || b.city) AS cus_address,
                       a.submit_date,
                       a.status,
                       d.tariff_code,
                       d.phase,
                       d.connection_type,
                       (SELECT MAX(comp_nm) FROM glcompm WHERE TRIM(comp_id) = TRIM(:compId)) AS Comp_NAME
                  FROM applications a,
                       applicant b,
                       wiring_land_detail d
                 WHERE a.status NOT IN ('E', 'D')
                   AND a.dept_id IN (
                         SELECT dept_id
                           FROM gldeptm
                          WHERE comp_id IN (
                                SELECT comp_id
                                  FROM glcompm
                                 WHERE TRIM(comp_id) = TRIM(:compId)
                                    OR TRIM(parent_id) = TRIM(:compId)
                          )
                       )
                   AND a.submit_date >= TO_DATE(:fromDate, 'yyyy/mm/dd')
                   AND a.submit_date <= TO_DATE(:toDate, 'yyyy/mm/dd')
                   AND {appTypeFilter}
                   AND b.Id_no = a.Id_no
                   AND a.application_id = d.application_id
                   AND a.dept_id = d.dept_id
                 ORDER BY 1, 2, 3";

            var result = new List<ProvinceWisePendingEstimationModel>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.CommandTimeout = 180;
                    cmd.Parameters.Add(new OracleParameter("compId", OracleDbType.Varchar2) { Value = trimmedCompId });
                    cmd.Parameters.Add(new OracleParameter("fromDate", OracleDbType.Varchar2) { Value = formattedFromDate });
                    cmd.Parameters.Add(new OracleParameter("toDate", OracleDbType.Varchar2) { Value = formattedToDate });
                    if (trimmedAppType != null)
                    {
                        cmd.Parameters.Add(new OracleParameter("apptype", OracleDbType.Varchar2) { Value = trimmedAppType });
                    }

                    await conn.OpenAsync();

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            result.Add(new ProvinceWisePendingEstimationModel
                            {
                                DeptId = SafeGetString(reader, "dept_id"),
                                ApplicationType = SafeGetString(reader, "application_type"),
                                ApplicationSubType = SafeGetString(reader, "application_sub_type"),
                                ApplicationNo = SafeGetString(reader, "application_no"),
                                ApplicationId = SafeGetString(reader, "application_id"),
                                Name = SafeGetString(reader, "name"),
                                CusAddress = SafeGetString(reader, "cus_address"),
                                SubmitDate = SafeGetDate(reader, "submit_date"),
                                Status = SafeGetString(reader, "status"),
                                TariffCode = SafeGetString(reader, "tariff_code"),
                                Phase = SafeGetString(reader, "phase"),
                                ConnectionType = SafeGetString(reader, "connection_type"),
                                CompName = SafeGetString(reader, "Comp_NAME")
                            });
                        }
                    }
                }

                return result;
            }
            catch (Exception ex)
            {
                logger.Error(
                    ex,
                    "GetProvinceWisePendingEstimation failed. compId={compId}, fromDate={fromDate}, toDate={toDate}, appType={appType}",
                    trimmedCompId,
                    formattedFromDate,
                    formattedToDate,
                    trimmedAppType);
                throw new Exception($"Database operation failed: {ex.Message}", ex);
            }
        }

        private static string SafeGetString(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            return reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal)?.ToString()?.Trim();
        }

        private static DateTime? SafeGetDate(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            return reader.IsDBNull(ordinal) ? (DateTime?)null : Convert.ToDateTime(reader.GetValue(ordinal));
        }
    }
}
