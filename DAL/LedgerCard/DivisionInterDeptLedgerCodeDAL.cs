using MISReports_Api.Models.LedgerCard;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Threading.Tasks;

namespace MISReports_Api.DAL.LedgerCard
{
    public class DivisionInterDeptLedgerCodeDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        private const string Sql = @"
            SELECT L.sc_dept_id,
                   L.dn_dept_id,
                   L.Gl_Cd,
                   L.Sub_ac,
                   (CASE
                        WHEN L.Status = 1 THEN 'New'
                        WHEN L.Status = 2 THEN 'Active'
                        WHEN L.Status = 3 THEN 'In-active'
                        ELSE L.Status || ''
                    END) AS status,
                   (SELECT MAX(comp_nm) FROM glcompm WHERE TRIM(comp_id) = TRIM(:compId)) AS COMP_NM
              FROM glindptm L
             WHERE L.sc_dept_id IN (
                     SELECT dept_id
                       FROM gldeptm
                      WHERE status = 2
                        AND comp_id IN (
                              SELECT comp_id
                                FROM glcompm
                               WHERE TRIM(comp_id) = TRIM(:compId)
                                  OR TRIM(parent_id) = TRIM(:compId)
                                  OR TRIM(grp_comp) = TRIM(:compId)
                        )
                   )
             ORDER BY L.sc_dept_id, L.Gl_Cd";

        public async Task<List<DivisionInterDeptLedgerCodeModel>> GetInterDeptLedgerCodes(string compId)
        {
            if (string.IsNullOrWhiteSpace(compId))
                throw new ArgumentException("Division / Company ID is required.", nameof(compId));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            var list = new List<DivisionInterDeptLedgerCodeModel>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(Sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.CommandTimeout = 180;
                    cmd.Parameters.Add(new OracleParameter("compId", OracleDbType.Varchar2) { Value = compId.Trim() });

                    await conn.OpenAsync();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            list.Add(new DivisionInterDeptLedgerCodeModel
                            {
                                ScDeptId = SafeGetString(reader, "sc_dept_id"),
                                DnDeptId = SafeGetString(reader, "dn_dept_id"),
                                GlCd = SafeGetString(reader, "Gl_Cd"),
                                SubAc = SafeGetString(reader, "Sub_ac"),
                                Status = SafeGetString(reader, "status"),
                                CompNm = SafeGetString(reader, "COMP_NM")
                            });
                        }
                    }
                }

                return list;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetInterDeptLedgerCodes failed for compId={compId}", compId);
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
    }
}
