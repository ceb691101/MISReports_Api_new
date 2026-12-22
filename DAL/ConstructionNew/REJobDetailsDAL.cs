using MISReports_Api.Models.ConstructionNew;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Globalization;
using System.Threading.Tasks;

namespace MISReports_Api.DAL.ConstructionNew
{
    public class REJobDetailsDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        private const string Sql = @"
            SELECT DISTINCT
                   (SELECT MAX(comp_id) FROM gldeptm WHERE TRIM(dept_id) = TRIM(a.dept_id)) AS province,
                   a.dept_id,
                   a.district,
                   a.Scheme_No,
                   aplia.APPLICATION_id,
                   b.total_cost AS Cost,
                   a.FUND_SOURCE
              FROM applications aplia,
                   wiring_land_detail_con a,
                   application_reference d,
                   spstdesthmt b,
                   spstdestdmt e
             WHERE aplia.APPLICATION_id = d.APPLICATION_id
               AND aplia.APPLICATION_id = a.APPLICATION_id
               AND d.APPLICATION_NO = b.STD_NO
               AND b.STD_NO = e.STD_NO
               AND a.dept_id = b.dept_id
               AND aplia.application_type IN ('RE', 'RI')
               AND aplia.submit_date >= TO_DATE(:fromDate, 'yyyy/mm/dd')
               AND aplia.submit_date <= TO_DATE(:toDate, 'yyyy/mm/dd')
             ORDER BY 1, 2, 3";

        public async Task<List<REJobDetailsModel>> GetREJobDetails(DateTime fromDate, DateTime toDate)
        {
            if (toDate.Date < fromDate.Date)
                throw new ArgumentException("To date cannot be earlier than from date.", nameof(toDate));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            string formattedFromDate = fromDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            string formattedToDate = toDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            var list = new List<REJobDetailsModel>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(Sql, conn))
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
                            list.Add(new REJobDetailsModel
                            {
                                Province = SafeGetString(reader, "province"),
                                DeptId = SafeGetString(reader, "dept_id"),
                                District = SafeGetString(reader, "district"),
                                SchemeNo = SafeGetString(reader, "Scheme_No"),
                                ApplicationId = SafeGetString(reader, "APPLICATION_id"),
                                Cost = SafeGetDecimal(reader, "Cost"),
                                FundSource = SafeGetString(reader, "FUND_SOURCE")
                            });
                        }
                    }
                }

                return list;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetREJobDetails failed for fromDate={fromDate}, toDate={toDate}", fromDate, toDate);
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
