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
    public class SoftCloseProvinceDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        private const string Sql = @"
            SELECT T1.project_no,
                   T1.std_cost,
                   T1.descr,
                   T1.fund_id,
                   (SELECT MAX(SUBSTR(chrg_gl_cd, 8, 5))
                      FROM pcjbtypm
                     WHERE dept_id = T1.dept_id
                       AND cat_cd = T1.cat_cd) AS c6,
                   T1.cat_cd,
                   T1.dept_id,
                   (SELECT MAX(comp_id)
                      FROM gldeptm
                     WHERE dept_id = T1.dept_id) AS Area,
                   T1.apr_dt1,
                   (CASE
                        WHEN T2.res_type LIKE '%MAT%' THEN 'MAT'
                        WHEN T2.res_type LIKE 'LAB%' THEN 'LAB'
                        ELSE 'OTH'
                    END) AS c8,
                   SUM(T2.commited_cost) AS commited_cost,
                   (SELECT MAX(comp_nm) FROM glcompm WHERE TRIM(comp_id) = TRIM(:compId)) AS cct_name
              FROM pcestdmt T2,
                   pcesthmt T1
             WHERE T2.estimate_no = T1.estimate_no
               AND T2.dept_id = T1.dept_id
               AND T1.dept_id IN (
                     SELECT dept_id
                       FROM gldeptm
                      WHERE comp_id IN (
                            SELECT comp_id
                              FROM glcompm
                             WHERE TRIM(parent_id) = TRIM(:compId)
                                OR TRIM(comp_id) = TRIM(:compId)
                      )
               )
               AND T1.status = 4
             GROUP BY T1.project_no,
                      T1.fund_id,
                      T1.descr,
                      T1.std_cost,
                      T1.cat_cd,
                      T2.commited_cost,
                      T1.dept_id,
                      T2.res_type,
                      T1.apr_dt1
             ORDER BY T1.project_no, T1.apr_dt1";

        public async Task<List<SoftCloseProvinceModel>> GetSoftCloseProvince(string compId)
        {
            if (string.IsNullOrWhiteSpace(compId))
                throw new ArgumentException("Province / Company ID is required.", nameof(compId));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            var list = new List<SoftCloseProvinceModel>();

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
                            list.Add(new SoftCloseProvinceModel
                            {
                                ProjectNo = SafeGetString(reader, "project_no"),
                                StdCost = SafeGetDecimal(reader, "std_cost"),
                                Descr = SafeGetString(reader, "descr"),
                                FundId = SafeGetString(reader, "fund_id"),
                                ChrgGlCd = SafeGetString(reader, "c6"),
                                CatCd = SafeGetString(reader, "cat_cd"),
                                DeptId = SafeGetString(reader, "dept_id"),
                                Area = SafeGetString(reader, "Area"),
                                AprDt1 = SafeGetDateTime(reader, "apr_dt1"),
                                ResourceType = SafeGetString(reader, "c8"),
                                CommitedCost = SafeGetDecimal(reader, "commited_cost"),
                                CctName = SafeGetString(reader, "cct_name")
                            });
                        }
                    }
                }

                return list;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetSoftCloseProvince failed for compId={compId}", compId);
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
