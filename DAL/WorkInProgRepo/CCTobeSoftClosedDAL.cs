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
    public class CCTobeSoftClosedDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        private const string Sql = @"
            SELECT b.cat_Cd,
                   b.project_No,
                   b.estimate_No,
                   b.dept_Id,
                   b.fund_Source,
                   b.descr,
                   b.std_Cost,
                   (CASE
                        WHEN b.Status = 1 THEN 'OPEN'
                        WHEN b.Status = 3 THEN 'TRANSFERED   '
                        WHEN b.Status = 6 THEN 'TO BE APPROVED (CONSTRUCTION REVISED JOBS)'
                        WHEN b.Status IN (5, 7, 25) THEN 'UNDER-REVISION'
                        WHEN b.Status IN (4) THEN 'SOFT-CLOSE'
                        WHEN b.Status = 19 THEN 'EXISTING JOB ENTRY'
                        WHEN b.Status = 22 THEN 'TO BE ALLOCATED TO CONTRACTOR'
                        WHEN b.Status IN (55, 56, 57, 58, 59) THEN 'TO BE APPROVED (DEPOT REVISED JOBS)'
                        WHEN b.Status IN (60) THEN 'REVISED JOB APPROVED.CONSUMER SHOULD BE PAY EXTRA AMOUNT'
                        WHEN b.Status IN (61) THEN 'To be Approved by CE (REVISED JOBS)'
                        ELSE 'UNKNOWN'
                    END) AS STATUS,
                   (SELECT MAX(dept_nm) FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS CCT_NAME
              FROM Spestcnd a,
                   Pcesthmt b
             WHERE a.project_No = b.project_No
               AND TRIM(a.dept_Id) = TRIM(:costctr)
               AND a.status IN ('F', 'B', 'O')
               AND b.status = 1
             ORDER BY b.cat_Cd, a.project_No";

        public async Task<List<CCTobeSoftClosedModel>> GetCCTobeSoftClosed(string costctr)
        {
            if (string.IsNullOrWhiteSpace(costctr))
                throw new ArgumentException("Cost center is required.", nameof(costctr));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            var list = new List<CCTobeSoftClosedModel>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(Sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.CommandTimeout = 180;
                    cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = costctr.Trim() });

                    await conn.OpenAsync();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            list.Add(new CCTobeSoftClosedModel
                            {
                                CatCd = SafeGetString(reader, "cat_Cd"),
                                ProjectNo = SafeGetString(reader, "project_No"),
                                EstimateNo = SafeGetString(reader, "estimate_No"),
                                DeptId = SafeGetString(reader, "dept_Id"),
                                FundSource = SafeGetString(reader, "fund_Source"),
                                Descr = SafeGetString(reader, "descr"),
                                StdCost = SafeGetDecimal(reader, "std_Cost"),
                                Status = SafeGetString(reader, "STATUS"),
                                CctName = SafeGetString(reader, "CCT_NAME")
                            });
                        }
                    }
                }

                return list;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetCCTobeSoftClosed failed for costctr={costctr}", costctr);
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
