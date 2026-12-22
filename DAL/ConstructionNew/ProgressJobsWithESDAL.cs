using MISReports_Api.Models.ConstructionNew;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Threading.Tasks;

namespace MISReports_Api.DAL.ConstructionNew
{
    public class ProgressJobsWithESDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        // Ordered by ES (sup_by), fund, contractor.
        // First branch: jobs with an estimate in pcesthmt.
        // Second branch: jobs whose estimate is only in pcesthtt (not in pcesthmt for any dept,
        // as in the original SQL).
        // Remarks use MAX() so a milestone with several matching pcmiledates rows
        // cannot fail the query with ORA-01427 (single-row subquery returns more than one row).
        private const string Sql = @"
            SELECT DISTINCT
                   A.file_no,
                   A.project_no,
                   TRIM(A.fund_id) AS fund_id,
                   A.decrp,
                   A.con_by,
                   A.sup_by,
                   B.cpercentage AS cpercentage,
                   (SELECT MAX(d.remarks)
                      FROM pcmiledates d
                     WHERE d.project_no = B.project_no
                       AND d.mile_id = B.mile_id
                       AND d.cpercentage = B.cpercentage
                       AND d.project_no IS NOT NULL) AS remarks,
                   C.file_ref,
                   D.std_cost,
                   (SELECT MAX(dept_nm) FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS CCT_NAME
              FROM pcmilesumary B,
                   pcinitialdata A,
                   estimate_referencebs C,
                   pcesthmt D
             WHERE A.dept_id = B.dept_id
               AND TRIM(A.file_no) = TRIM(B.project_no)
               AND TRIM(A.file_no) = C.westimate_no
               AND A.dept_id = C.dept_id
               AND TRIM(A.dept_id) = TRIM(:costctr)
               AND B.cpercentage >= :fromNo
               AND B.cpercentage <= :toNo
               AND TRIM(D.estimate_no) = TRIM(C.westimate_no)
               AND D.dept_id = C.dept_id
             GROUP BY A.con_by,
                      TRIM(A.fund_id),
                      A.file_no,
                      A.project_no,
                      A.sup_by,
                      A.decrp,
                      B.cpercentage,
                      B.project_no,
                      C.file_ref,
                      B.mile_id,
                      C.westimate_no,
                      C.dept_id,
                      D.std_cost
            UNION ALL
            SELECT DISTINCT
                   A.file_no,
                   A.project_no,
                   TRIM(A.fund_id) AS fund_id,
                   A.decrp,
                   A.con_by,
                   A.sup_by,
                   B.cpercentage AS cpercentage,
                   (SELECT MAX(d.remarks)
                      FROM pcmiledates d
                     WHERE d.project_no = B.project_no
                       AND d.mile_id = B.mile_id
                       AND d.cpercentage = B.cpercentage) AS remarks,
                   C.file_ref,
                   D.std_cost,
                   (SELECT MAX(dept_nm) FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS CCT_NAME
              FROM pcmilesumary B,
                   pcinitialdata A,
                   estimate_referencebs C,
                   pcesthtt D
             WHERE A.dept_id = B.dept_id
               AND TRIM(A.file_no) = TRIM(B.project_no)
               AND TRIM(A.file_no) = C.westimate_no
               AND A.dept_id = C.dept_id
               AND TRIM(A.dept_id) = TRIM(:costctr)
               AND B.cpercentage >= :fromNo
               AND B.cpercentage <= :toNo
               AND TRIM(D.estimate_no) = TRIM(C.westimate_no)
               AND D.dept_id = C.dept_id
               AND D.estimate_no NOT IN (
                     SELECT h.estimate_no
                       FROM pcesthmt h
                      WHERE TRIM(h.estimate_no) = TRIM(D.estimate_no)
               )
             GROUP BY A.con_by,
                      TRIM(A.fund_id),
                      A.file_no,
                      A.project_no,
                      A.sup_by,
                      A.decrp,
                      B.cpercentage,
                      B.project_no,
                      C.file_ref,
                      B.mile_id,
                      C.westimate_no,
                      C.dept_id,
                      D.std_cost
             ORDER BY 6, 3, 5";

        public async Task<List<ProgressJobsWithESModel>> GetProgressJobsWithES(
            string costctr,
            decimal fromNo,
            decimal toNo)
        {
            if (string.IsNullOrWhiteSpace(costctr))
                throw new ArgumentException("Cost center is required.", nameof(costctr));

            if (toNo < fromNo)
                throw new ArgumentException("To No cannot be less than From No.", nameof(toNo));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            string trimmedCostCtr = costctr.Trim();
            var list = new List<ProgressJobsWithESModel>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(Sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.CommandTimeout = 180;
                    cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = trimmedCostCtr });
                    cmd.Parameters.Add(new OracleParameter("fromNo", OracleDbType.Decimal) { Value = fromNo });
                    cmd.Parameters.Add(new OracleParameter("toNo", OracleDbType.Decimal) { Value = toNo });

                    await conn.OpenAsync();

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            list.Add(new ProgressJobsWithESModel
                            {
                                FileNo = SafeGetString(reader, "file_no"),
                                ProjectNo = SafeGetString(reader, "project_no"),
                                FundId = SafeGetString(reader, "fund_id"),
                                Decrp = SafeGetString(reader, "decrp"),
                                ConBy = SafeGetString(reader, "con_by"),
                                SupBy = SafeGetString(reader, "sup_by"),
                                CPercentage = SafeGetDecimal(reader, "cpercentage"),
                                Remarks = SafeGetString(reader, "remarks"),
                                FileRef = SafeGetString(reader, "file_ref"),
                                StdCost = SafeGetDecimal(reader, "std_cost"),
                                CctName = SafeGetString(reader, "CCT_NAME")
                            });
                        }
                    }
                }

                return list;
            }
            catch (Exception ex)
            {
                logger.Error(
                    ex,
                    "GetProgressJobsWithES failed. costctr={costctr}, fromNo={fromNo}, toNo={toNo}",
                    trimmedCostCtr,
                    fromNo,
                    toNo);
                throw new Exception($"Database operation failed: {ex.Message}", ex);
            }
        }

        private static string SafeGetString(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            return reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal)?.ToString()?.Trim();
        }

        private static decimal? SafeGetDecimal(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal)) return null;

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
