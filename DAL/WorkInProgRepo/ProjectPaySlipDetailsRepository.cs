using MISReports_Api.Models;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Globalization;
using System.Threading.Tasks;

namespace MISReports_Api.DAL
{
    public class ProjectPaySlipDetailsRepository
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        public async Task<List<ProjectPaySlipDetailsModel>> GetProjectPaySlipDetails(
            string costctr,
            DateTime fromDate,
            DateTime toDate)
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
            string formattedFromDate = fromDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            string formattedToDate = toDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            var result = new List<ProjectPaySlipDetailsModel>();

            const string sql = @"
                SELECT T2.doc_no,
                       T2.Doc_dt,
                       T3.project_no,
                       T3.res_cd,
                       (CASE
                           WHEN T3.add_ded = 'DED' THEN -T3.trx_amt
                           WHEN T3.add_ded = 'ADD' THEN T3.trx_amt
                           ELSE NULL
                        END) AS trx_amt,
                       (SELECT payee
                          FROM cbpmthmt
                         WHERE doc_no = T2.doc_no
                           AND TRIM(dept_id) = TRIM(:costctr)
                           AND ROWNUM = 1) AS payee,
                       (SELECT dept_nm
                          FROM gldeptm
                         WHERE TRIM(dept_id) = TRIM(:costctr)
                           AND ROWNUM = 1) AS CCT_NAME
                  FROM pctrxhmt T2,
                       pctrxdmt T3
                 WHERE T3.doc_no = T2.doc_no
                   AND T3.doc_pf = T2.doc_pf
                   AND T2.dept_id = T3.dept_id
                   AND TRIM(T2.dept_id) = TRIM(:costctr)
                   AND T3.res_cd NOT LIKE '%MAT%'
                   AND T2.acct_dt >= TO_DATE(:fromDate, 'yyyy/mm/dd')
                   AND T2.acct_dt <= TO_DATE(:toDate, 'yyyy/mm/dd')
                   AND (T2.doc_pf LIKE 'PS%PRJ%'
                        OR T2.doc_pf LIKE 'PS%PROJ%'
                        OR T2.doc_pf LIKE '%PRJ%')
                 GROUP BY T2.doc_no,
                          T2.Doc_dt,
                          T3.project_no,
                          T3.res_cd,
                          (CASE
                              WHEN T3.add_ded = 'DED' THEN -T3.trx_amt
                              WHEN T3.add_ded = 'ADD' THEN T3.trx_amt
                              ELSE NULL
                           END)
                 ORDER BY T2.doc_no,
                          T2.Doc_dt,
                          T3.project_no,
                          T3.res_cd";

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.CommandTimeout = 180;
                    cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = trimmedCostCenter });
                    cmd.Parameters.Add(new OracleParameter("fromDate", OracleDbType.Varchar2) { Value = formattedFromDate });
                    cmd.Parameters.Add(new OracleParameter("toDate", OracleDbType.Varchar2) { Value = formattedToDate });

                    await conn.OpenAsync();

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            result.Add(new ProjectPaySlipDetailsModel
                            {
                                DocNo = SafeGetString(reader, "doc_no"),
                                DocDt = SafeGetNullableDateTime(reader, "Doc_dt"),
                                ProjectNo = SafeGetString(reader, "project_no"),
                                ResCd = SafeGetString(reader, "res_cd"),
                                TrxAmt = SafeGetNullableDecimal(reader, "trx_amt"),
                                Payee = SafeGetString(reader, "payee"),
                                CctName = SafeGetString(reader, "CCT_NAME")
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                logger.Error(
                    ex,
                    "GetProjectPaySlipDetails failed. costctr={costctr}, fromDate={fromDate}, toDate={toDate}",
                    trimmedCostCenter,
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

        private static DateTime? SafeGetNullableDateTime(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal)) return null;

            return Convert.ToDateTime(reader.GetValue(ordinal), CultureInfo.InvariantCulture);
        }

        private static decimal? SafeGetNullableDecimal(OracleDataReader reader, string columnName)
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
