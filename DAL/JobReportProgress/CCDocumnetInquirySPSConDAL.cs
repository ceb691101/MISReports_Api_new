
using MISReports_Api.Models.JobReportProgress;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using Oracle.ManagedDataAccess.Types;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Globalization;
using System.Threading.Tasks;

namespace MISReports_Api.DAL.JobReportProgress
{
    public class CCDocumnetInquirySPSConDAL
    {
        private static readonly NLog.Logger logger =
            NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        private const string Sql = @"
SELECT
    a.status,
    a.fund_id,
    a.estimate_no,
    a.cat_cd,
    a.std_cost AS Work_cost,
    d.total_cost AS standard_cost,
    '' AS project_no,
    a.descr,
    CASE
        WHEN a.status = 75 THEN 'New'
        WHEN a.status IN (44) THEN 'ES Validation'
        WHEN a.status IN (80,46) THEN 'To be Approved by EE'
        WHEN a.status IN (85,47) THEN 'Approved by EE/To be Approved by CE'
        WHEN a.status IN (95,48) THEN 'Approved by CE/To be Approved by DGM'
        WHEN a.status = 22 THEN 'Approved Estimate'
        WHEN a.status = 31 THEN 'Estimate Rejected '
        ELSE NULL
    END AS tran_status,
    (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS CCT_NAME
FROM pcesthtt a, spstdesthmt d, estimate_referencebs e
WHERE a.dept_id = :costctr
AND a.etimate_dt >= TO_DATE(:fromDate, 'yyyy/mm/dd')
AND a.etimate_dt <= TO_DATE(:toDate, 'yyyy/mm/dd')
AND TRIM(e.sestimate_no) = TRIM(d.app_no)
AND TRIM(e.westimate_no) = TRIM(a.estimate_no)
AND a.status IN (75,80,85,95,22,31,46,47,48,44)
GROUP BY
    CASE
        WHEN a.status = 75 THEN 'New'
        WHEN a.status IN (44) THEN 'ES Validation'
        WHEN a.status IN (80,46) THEN 'To be Approved by EE'
        WHEN a.status IN (85,47) THEN 'Approved by EE/To be Approved by CE'
        WHEN a.status IN (95,48) THEN 'Approved by CE/To be Approved by DGM'
        WHEN a.status = 22 THEN 'Approved Estimate'
        WHEN a.status = 31 THEN 'Estimate Rejected '
        ELSE NULL
    END,
    a.fund_id,
    a.estimate_no,
    a.cat_cd,
    a.std_cost,
    a.descr,
    a.status,
    a.project_no,
    d.total_cost

UNION ALL

SELECT
    a.status,
    a.fund_id,
    a.estimate_no,
    a.cat_cd,
    a.std_cost AS Work_cost,
    d.total_cost AS standard_cost,
    a.project_no,
    a.descr,
    CASE
        WHEN a.status IN (25) THEN 'Revised and can be modified before sending validation '
        WHEN a.status IN (57,58,61) THEN 'Revised and under approvals'
        WHEN a.status IN (1) THEN 'Open Jobs'
        WHEN a.status IN (4) THEN 'Soft-close EE'
        WHEN a.status IN (7) THEN 'Soft-close PE'
        ELSE NULL
    END AS tran_status,
    (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS CCT_NAME
FROM pcesthmt a, spstdesthmt d, estimate_referencebs e
WHERE a.dept_id = :costctr
AND a.etimate_dt >= TO_DATE(:fromDate, 'yyyy/mm/dd')
AND a.etimate_dt <= TO_DATE(:toDate, 'yyyy/mm/dd')
AND TRIM(e.sestimate_no) = TRIM(d.app_no)
AND TRIM(e.westimate_no) = TRIM(a.estimate_no)
AND a.status IN (25,57,58,61,1,4,7)
GROUP BY
    CASE
        WHEN a.status IN (25) THEN 'Revised and can be modified before sending validation '
        WHEN a.status IN (57,58,61) THEN 'Revised and under approvals'
        WHEN a.status IN (1) THEN 'Open Jobs'
        WHEN a.status IN (4) THEN 'Soft-close EE'
        WHEN a.status IN (7) THEN 'Soft-close PE'
        ELSE NULL
    END,
    a.fund_id,
    a.estimate_no,
    a.cat_cd,
    a.std_cost,
    a.descr,
    a.status,
    a.project_no,
    d.total_cost

UNION ALL

SELECT
    a.status,
    a.fund_id,
    a.estimate_no,
    a.cat_cd,
    a.std_cost,
    0 AS standard_cost,
    '' AS project_no,
    a.descr,
    CASE
        WHEN a.status = 75 THEN 'New'
        WHEN a.status IN (44) THEN 'ES Validation'
        WHEN a.status IN (80,46) THEN 'To be Approved by EE'
        WHEN a.status IN (85,47) THEN 'Approved by EE/To be Approved by CE'
        WHEN a.status IN (95,48) THEN 'Approved by CE/To be Approved by DGM'
        WHEN a.status = 22 THEN 'Approved Estimate'
        WHEN a.status = 31 THEN 'Estimate Rejected '
        ELSE NULL
    END AS tran_status,
    (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS CCT_NAME
FROM pcesthtt a
WHERE a.dept_id = :costctr
AND a.etimate_dt >= TO_DATE(:fromDate, 'yyyy/mm/dd')
AND a.etimate_dt <= TO_DATE(:toDate, 'yyyy/mm/dd')
AND a.status IN (75,80,85,95,22,31,46,47,48,44)
AND TRIM(a.estimate_no) NOT IN
(
    SELECT TRIM(e.westimate_no)
    FROM estimate_referencebs e
    WHERE a.dept_id = e.dept_id
)
GROUP BY
    CASE
        WHEN a.status = 75 THEN 'New'
        WHEN a.status IN (44) THEN 'ES Validation'
        WHEN a.status IN (80,46) THEN 'To be Approved by EE'
        WHEN a.status IN (85,47) THEN 'Approved by EE/To be Approved by CE'
        WHEN a.status IN (95,48) THEN 'Approved by CE/To be Approved by DGM'
        WHEN a.status = 22 THEN 'Approved Estimate'
        WHEN a.status = 31 THEN 'Estimate Rejected '
        ELSE NULL
    END,
    a.fund_id,
    a.estimate_no,
    a.cat_cd,
    a.std_cost,
    a.descr,
    a.status,
    a.project_no

UNION ALL

SELECT
    a.status,
    a.fund_id,
    a.estimate_no,
    a.cat_cd,
    a.std_cost,
    0 AS standard_cost,
    a.project_no,
    a.descr,
    CASE
        WHEN a.status IN (25) THEN 'Revised and can be modified before sending validation '
        WHEN a.status IN (57,58,61) THEN 'Revised and under approvals'
        WHEN a.status IN (1) THEN 'Open Jobs'
        WHEN a.status IN (3) THEN 'Hard Close Jobs'
        WHEN a.status IN (4) THEN 'Soft-close EE'
        WHEN a.status IN (7) THEN 'Soft-close PE'
        ELSE NULL
    END AS tran_status,
    (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS CCT_NAME
FROM pcesthmt a
WHERE a.dept_id = :costctr
AND a.etimate_dt >= TO_DATE(:fromDate, 'yyyy/mm/dd')
AND a.etimate_dt <= TO_DATE(:toDate, 'yyyy/mm/dd')
AND a.status IN (25,57,58,61,1,4,7,3)
AND TRIM(a.estimate_no) NOT IN
(
    SELECT TRIM(e.westimate_no)
    FROM estimate_referencebs e
    WHERE a.dept_id = e.dept_id
)
GROUP BY
    CASE
        WHEN a.status IN (25) THEN 'Revised and can be modified before sending validation '
        WHEN a.status IN (57,58,61) THEN 'Revised and under approvals'
        WHEN a.status IN (1) THEN 'Open Jobs'
        WHEN a.status IN (3) THEN 'Hard Close Jobs'
        WHEN a.status IN (4) THEN 'Soft-close EE'
        WHEN a.status IN (7) THEN 'Soft-close PE'
        ELSE NULL
    END,
    a.fund_id,
    a.estimate_no,
    a.cat_cd,
    a.std_cost,
    a.descr,
    a.status,
    a.project_no

ORDER BY 8, 1 DESC, 3";

        public async Task<List<CCDocumnetInquirySPSConModel>>
            GetCCDocumnetInquirySPSCon(
                string costctr,
                DateTime fromDate,
                DateTime toDate)
        {
            if (string.IsNullOrWhiteSpace(costctr))
                throw new ArgumentException(
                    "Cost center is required.", nameof(costctr));

            if (toDate.Date < fromDate.Date)
                throw new ArgumentException(
                    "To date cannot be earlier than from date.",
                    nameof(toDate));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException(
                    "HQOracle connection string is missing.");

            string trimmedCostCtr = costctr.Trim();

            string formattedFromDate =
                fromDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);

            string formattedToDate =
                toDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);

            var list = new List<CCDocumnetInquirySPSConModel>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(Sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.CommandTimeout = 180;

                    cmd.Parameters.Add(
                        "costctr",
                        OracleDbType.Varchar2).Value = trimmedCostCtr;

                    cmd.Parameters.Add(
                        "fromDate",
                        OracleDbType.Varchar2).Value = formattedFromDate;

                    cmd.Parameters.Add(
                        "toDate",
                        OracleDbType.Varchar2).Value = formattedToDate;

                    await conn.OpenAsync();

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            list.Add(new CCDocumnetInquirySPSConModel
                            {
                                Status = SafeGetInt(reader, "status"),
                                FundId = SafeGetString(reader, "fund_id"),
                                EstimateNo = SafeGetString(reader, "estimate_no"),
                                CatCd = SafeGetString(reader, "cat_cd"),
                                WorkCost = SafeGetDecimal(reader, "work_cost"),
                                StandardCost = SafeGetDecimal(reader, "standard_cost"),
                                ProjectNo = SafeGetString(reader, "project_no"),
                                Descr = SafeGetString(reader, "descr"),
                                TranStatus = SafeGetString(reader, "tran_status"),
                                CctName = SafeGetString(reader, "cct_name")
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
                    "GetCCDocumnetInquirySPSCon failed. costctr={costctr}, fromDate={fromDate}, toDate={toDate}",
                    trimmedCostCtr,
                    formattedFromDate,
                    formattedToDate);

                // Preserve the original exception and stack trace.
                throw;
            }
        }

        private static string SafeGetString(
            OracleDataReader reader,
            string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);

            if (reader.IsDBNull(ordinal))
                return null;

            return Convert.ToString(
                reader.GetValue(ordinal),
                CultureInfo.InvariantCulture)?.Trim();
        }

        private static int? SafeGetInt(
            OracleDataReader reader,
            string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);

            if (reader.IsDBNull(ordinal))
                return null;

            string rawValue = Convert.ToString(
                reader.GetValue(ordinal),
                CultureInfo.InvariantCulture);

            if (!decimal.TryParse(
                    rawValue,
                    NumberStyles.Number | NumberStyles.AllowExponent,
                    CultureInfo.InvariantCulture,
                    out decimal value))
            {
                throw new InvalidCastException(
                    "Column '" + columnName +
                    "' could not be converted to an integer. Value: " +
                    rawValue);
            }

            if (value != decimal.Truncate(value) ||
                value < int.MinValue ||
                value > int.MaxValue)
            {
                throw new OverflowException(
                    "Column '" + columnName +
                    "' is outside the Int32 range. Value: " +
                    rawValue);
            }

            return (int)value;
        }

        // WORK_COST (pcesthtt/pcesthmt.std_cost) is an unconstrained Oracle NUMBER that can hold up to 38
        // significant digits (e.g. 5438730.891999999992549419403076171875). .NET decimal holds ~28, so
        // OracleDataReader.GetValue()/OracleDecimal.Value overflow. Reduce to 28 significant digits first.
        private static decimal? SafeGetDecimal(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;

            OracleDecimal raw = reader.GetOracleDecimal(ordinal);
            try
            {
                return OracleDecimal.SetPrecision(raw, 28).Value;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Cannot convert column {columnName} (value {raw}) to decimal: {ex.Message}", ex);
            }
        }
    }
}
