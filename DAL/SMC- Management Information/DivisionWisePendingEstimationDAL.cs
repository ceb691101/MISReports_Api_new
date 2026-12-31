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
    public class DivisionWisePendingEstimationDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        public async Task<List<DivisionWisePendingEstimationModel>> GetDivisionWisePendingEstimation(
            string compId,
            DateTime fromDate,
            DateTime toDate)
        {
            if (string.IsNullOrWhiteSpace(compId))
                throw new ArgumentException("Division / Region ID is required.", nameof(compId));

            if (toDate.Date < fromDate.Date)
                throw new ArgumentException("To date cannot be earlier than from date.", nameof(toDate));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            string trimmedCompId = compId.Trim();
            string formattedFromDate = fromDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            string formattedToDate = toDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);

            const string sql = @"
                SELECT DISTINCT
                    (
                        SELECT comp_nm
                        FROM glcompm
                        WHERE comp_id IN (
                            SELECT CASE
                                       WHEN lvl_no = 60 THEN comp_id
                                       ELSE parent_id
                                   END
                            FROM glcompm
                            WHERE comp_id IN (
                                SELECT comp_id
                                FROM gldeptm
                                WHERE dept_id = a.dept_id
                            )
                        )
                    ) AS Province_Name,

                    (
                        SELECT CASE
                                   WHEN lvl_no = 60 THEN comp_id
                                   ELSE parent_id
                               END
                        FROM glcompm
                        WHERE comp_id IN (
                            SELECT comp_id
                            FROM gldeptm
                            WHERE dept_id = a.dept_id
                        )
                    ) AS Province,

                    a.dept_id,
                    a.application_type,

                    (
                        SELECT DISTINCT Description
                        FROM applicationsubtypes
                        WHERE AppSUBTYPE = a.application_sub_type
                    ) AS application_sub_type,

                    a.application_no,
                    a.application_id,

                    b.first_name || ' ' || b.last_name AS name,

                    b.street_address || ' ' || b.suburb || ' ' || b.city AS cus_address,

                    a.submit_date,
                    a.status,

                    d.tariff_code,
                    d.phase,
                    d.connection_type,

                    (
                        SELECT comp_nm
                        FROM glcompm
                        WHERE comp_id = (
                            CASE
                                WHEN :compId IN ('DD1', 'DISCO1') THEN 'DISCO1'
                                WHEN :compId IN ('DD2', 'DISCO2') THEN 'DISCO2'
                                WHEN :compId IN ('DD3', 'DISCO3') THEN 'DISCO3'
                                WHEN :compId IN ('DD4', 'DISCO4') THEN 'DISCO4'
                                ELSE :compId
                            END
                        )
                    ) AS comp_name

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
                        WHERE comp_id = (
                            CASE
                                WHEN :compId IN ('DD1', 'DISCO1') THEN 'DISCO1'
                                WHEN :compId IN ('DD2', 'DISCO2') THEN 'DISCO2'
                                WHEN :compId IN ('DD3', 'DISCO3') THEN 'DISCO3'
                                WHEN :compId IN ('DD4', 'DISCO4') THEN 'DISCO4'
                                ELSE :compId
                            END
                        )
                        OR parent_id = (
                            CASE
                                WHEN :compId IN ('DD1', 'DISCO1') THEN 'DISCO1'
                                WHEN :compId IN ('DD2', 'DISCO2') THEN 'DISCO2'
                                WHEN :compId IN ('DD3', 'DISCO3') THEN 'DISCO3'
                                WHEN :compId IN ('DD4', 'DISCO4') THEN 'DISCO4'
                                ELSE :compId
                            END
                        )
                        OR grp_comp = (
                            CASE
                                WHEN :compId IN ('DD1', 'DISCO1') THEN 'DISCO1'
                                WHEN :compId IN ('DD2', 'DISCO2') THEN 'DISCO2'
                                WHEN :compId IN ('DD3', 'DISCO3') THEN 'DISCO3'
                                WHEN :compId IN ('DD4', 'DISCO4') THEN 'DISCO4'
                                ELSE :compId
                            END
                        )
                    )
                )

                AND a.submit_date >= TO_DATE(:fromDate, 'yyyy/mm/dd')
                AND a.submit_date <= TO_DATE(:toDate, 'yyyy/mm/dd')

                AND a.application_type IN ('NC', 'CR')
                AND a.application_sub_type NOT IN ('CS', 'SL')

                AND b.Id_no = a.Id_no

                AND a.application_id = d.application_id
                AND a.dept_id = d.dept_id

                ORDER BY 1, 2, 3";

            var result = new List<DivisionWisePendingEstimationModel>();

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

                    await conn.OpenAsync();

                    using (var reader = (OracleDataReader)await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            result.Add(new DivisionWisePendingEstimationModel
                            {
                                ProvinceName = SafeGetString(reader, "Province_Name"),
                                Province = SafeGetString(reader, "Province"),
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
                                CompName = SafeGetString(reader, "comp_name")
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
                    "GetDivisionWisePendingEstimation failed. compId={compId}, fromDate={fromDate}, toDate={toDate}",
                    trimmedCompId,
                    formattedFromDate,
                    formattedToDate);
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
