using MISReports_Api.Models;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Threading.Tasks;

namespace MISReports_Api.DAL
{
    public class UpcomingPayments20MDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        private const string MainQuery = @"
SELECT
    a.doc_no,
    (SELECT MAX(sup_nm) FROM cbsupm WHERE sup_cd = a.sup_cd AND status = 2 AND dept_id = a.dept_id) AS Payee,
    a.cur_cd,
    a.non_taxabl,
    a.due_dt,
    (CASE
        WHEN a.status = 1 THEN 'New'
        WHEN a.status = 2 THEN '1st. Send for Approval'
        WHEN a.status = 3 THEN 'Approved'
        WHEN a.status = 4 THEN 'Rejected'
        WHEN a.status = 5 THEN 'Payment voucher generated'
        WHEN a.status = 6 THEN '2nd sent for approval'
        WHEN a.status = 7 THEN 'Approved once'
        WHEN a.status = 8 THEN 'Rejected once'
        WHEN a.status = 9 THEN 'Unpost cancel'
        WHEN a.status = 10 THEN 'Post Cancel'
        WHEN a.status = 0 THEN 'Transferred to main'
        ELSE NULL
    END) AS tran_status,
    a.inv_amt,
    a.dept_id,
    (SELECT MAX(dept_nm) FROM gldeptm WHERE dept_id = a.dept_id) AS CCT_NAME
FROM CBPINHTT a
WHERE a.due_dt >= TO_DATE(:curDate, 'yyyy/mm/dd')
  AND a.inv_amt IS NOT NULL
  AND a.non_taxabl > 20000000
ORDER BY a.due_dt, a.doc_no";

        private const string ChartQuery = @"
SELECT COMP_NM,
       SUM(ACTUAL) AS ACTUAL,
       SUM(ForeCast) AS FORECAST
FROM (
    SELECT
        (CASE
            WHEN (b1.comp_id = 'GENE' OR b1.parent_id = 'GENE' OR b1.grp_comp = 'GENE') THEN 'GENE'
            WHEN (b1.comp_id = 'TRANS' OR b1.parent_id = 'TRANS' OR b1.grp_comp = 'TRANS') THEN 'TRANS'
            WHEN (b1.comp_id = 'DISCO1' OR b1.parent_id = 'DISCO1' OR b1.grp_comp = 'DISCO1') THEN 'DISCO1'
            WHEN (b1.comp_id = 'DISCO2' OR b1.parent_id = 'DISCO2' OR b1.grp_comp = 'DISCO2') THEN 'DISCO2'
            WHEN (b1.comp_id = 'DISCO3' OR b1.parent_id = 'DISCO3' OR b1.grp_comp = 'DISCO3') THEN 'DISCO3'
            WHEN (b1.comp_id = 'DISCO4' OR b1.parent_id = 'DISCO4' OR b1.grp_comp = 'DISCO4') THEN 'DISCO4'
            WHEN (b1.comp_id = 'AGMAM' OR b1.parent_id = 'AGMAM' OR b1.grp_comp = 'AGMAM') THEN 'AGMAM'
            WHEN (b1.comp_id = 'AGMPRJ' OR b1.parent_id = 'AGMPRJ' OR b1.grp_comp = 'AGMPRJ') THEN 'AGMPRJ'
            WHEN (b1.comp_id = 'AFMHQ' OR b1.parent_id = 'AFMHQ' OR b1.grp_comp = 'AFMHQ') THEN 'AFMHQ'
            ELSE b1.comp_id
        END) AS COMP_NM,
        (NVL(ROUND(SUM(C.Dr_Amt), 2), 0.00) - NVL(ROUND(SUM(C.Cr_Amt), 2), 0.00)) AS ACTUAL,
        0.00 AS ForeCast
    FROM cbpmthmt D, cbpmtemt C, gldeptm a1, glcompm b1
    WHERE C.exp_cd LIKE 'E%'
      AND D.due_dt >= TO_DATE('2019/01/01', 'yyyy/mm/dd')
      AND C.doc_no = D.doc_no
      AND C.doc_pf = D.doc_pf
      AND C.dept_id = D.dept_id
      AND a1.status = 2
      AND b1.status = 2
      AND a1.comp_id = b1.comp_id
      AND b1.lvl_no < 90
      AND C.dept_id = a1.dept_id
    GROUP BY
        (CASE
            WHEN (b1.comp_id = 'GENE' OR b1.parent_id = 'GENE' OR b1.grp_comp = 'GENE') THEN 'GENE'
            WHEN (b1.comp_id = 'TRANS' OR b1.parent_id = 'TRANS' OR b1.grp_comp = 'TRANS') THEN 'TRANS'
            WHEN (b1.comp_id = 'DISCO1' OR b1.parent_id = 'DISCO1' OR b1.grp_comp = 'DISCO1') THEN 'DISCO1'
            WHEN (b1.comp_id = 'DISCO2' OR b1.parent_id = 'DISCO2' OR b1.grp_comp = 'DISCO2') THEN 'DISCO2'
            WHEN (b1.comp_id = 'DISCO3' OR b1.parent_id = 'DISCO3' OR b1.grp_comp = 'DISCO3') THEN 'DISCO3'
            WHEN (b1.comp_id = 'DISCO4' OR b1.parent_id = 'DISCO4' OR b1.grp_comp = 'DISCO4') THEN 'DISCO4'
            WHEN (b1.comp_id = 'AGMAM' OR b1.parent_id = 'AGMAM' OR b1.grp_comp = 'AGMAM') THEN 'AGMAM'
            WHEN (b1.comp_id = 'AGMPRJ' OR b1.parent_id = 'AGMPRJ' OR b1.grp_comp = 'AGMPRJ') THEN 'AGMPRJ'
            WHEN (b1.comp_id = 'AFMHQ' OR b1.parent_id = 'AFMHQ' OR b1.grp_comp = 'AFMHQ') THEN 'AFMHQ'
            ELSE b1.comp_id
        END)
    UNION ALL
    SELECT
        (CASE
            WHEN (b1.comp_id = 'GENE' OR b1.parent_id = 'GENE' OR b1.grp_comp = 'GENE') THEN 'GENE'
            WHEN (b1.comp_id = 'TRANS' OR b1.parent_id = 'TRANS' OR b1.grp_comp = 'TRANS') THEN 'TRANS'
            WHEN (b1.comp_id = 'DISCO1' OR b1.parent_id = 'DISCO1' OR b1.grp_comp = 'DISCO1') THEN 'DISCO1'
            WHEN (b1.comp_id = 'DISCO2' OR b1.parent_id = 'DISCO2' OR b1.grp_comp = 'DISCO2') THEN 'DISCO2'
            WHEN (b1.comp_id = 'DISCO3' OR b1.parent_id = 'DISCO3' OR b1.grp_comp = 'DISCO3') THEN 'DISCO3'
            WHEN (b1.comp_id = 'DISCO4' OR b1.parent_id = 'DISCO4' OR b1.grp_comp = 'DISCO4') THEN 'DISCO4'
            WHEN (b1.comp_id = 'AGMAM' OR b1.parent_id = 'AGMAM' OR b1.grp_comp = 'AGMAM') THEN 'AGMAM'
            WHEN (b1.comp_id = 'AGMPRJ' OR b1.parent_id = 'AGMPRJ' OR b1.grp_comp = 'AGMPRJ') THEN 'AGMPRJ'
            WHEN (b1.comp_id = 'AFMHQ' OR b1.parent_id = 'AFMHQ' OR b1.grp_comp = 'AFMHQ') THEN 'AFMHQ'
            ELSE b1.comp_id
        END) AS COMP_NM,
        0.00 AS ACTUAL,
        (NVL(ROUND(SUM(b.Dr_Amt), 2), 0.00) - NVL(ROUND(SUM(b.Cr_Amt), 2), 0.00)) AS ForeCast
    FROM CBPINHTT a, cbpinett b, gldeptm a1, glcompm b1
    WHERE a.due_dt >= (SELECT sysdate FROM dual)
      AND a.doc_no = b.doc_no
      AND a.dept_id = b.dept_id
      AND b.exp_cd LIKE 'E%'
      AND a.doc_pf = b.doc_pf
      AND b.dept_id = a1.dept_id
      AND a1.status = 2
      AND b1.status = 2
      AND a1.comp_id = b1.comp_id
      AND b1.lvl_no < 90
    GROUP BY
        (CASE
            WHEN (b1.comp_id = 'GENE' OR b1.parent_id = 'GENE' OR b1.grp_comp = 'GENE') THEN 'GENE'
            WHEN (b1.comp_id = 'TRANS' OR b1.parent_id = 'TRANS' OR b1.grp_comp = 'TRANS') THEN 'TRANS'
            WHEN (b1.comp_id = 'DISCO1' OR b1.parent_id = 'DISCO1' OR b1.grp_comp = 'DISCO1') THEN 'DISCO1'
            WHEN (b1.comp_id = 'DISCO2' OR b1.parent_id = 'DISCO2' OR b1.grp_comp = 'DISCO2') THEN 'DISCO2'
            WHEN (b1.comp_id = 'DISCO3' OR b1.parent_id = 'DISCO3' OR b1.grp_comp = 'DISCO3') THEN 'DISCO3'
            WHEN (b1.comp_id = 'DISCO4' OR b1.parent_id = 'DISCO4' OR b1.grp_comp = 'DISCO4') THEN 'DISCO4'
            WHEN (b1.comp_id = 'AGMAM' OR b1.parent_id = 'AGMAM' OR b1.grp_comp = 'AGMAM') THEN 'AGMAM'
            WHEN (b1.comp_id = 'AGMPRJ' OR b1.parent_id = 'AGMPRJ' OR b1.grp_comp = 'AGMPRJ') THEN 'AGMPRJ'
            WHEN (b1.comp_id = 'AFMHQ' OR b1.parent_id = 'AFMHQ' OR b1.grp_comp = 'AFMHQ') THEN 'AFMHQ'
            ELSE b1.comp_id
        END)
)
GROUP BY COMP_NM
ORDER BY COMP_NM";

        public async Task<UpcomingPayments20MResponse> GetReportAsync(string curDate)
        {
            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            var response = new UpcomingPayments20MResponse();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                {
                    await conn.OpenAsync();

                    using (var cmd = new OracleCommand(MainQuery, conn))
                    {
                        cmd.BindByName = true;
                        cmd.CommandType = CommandType.Text;
                        cmd.CommandTimeout = 120;
                        cmd.Parameters.Add("curDate", OracleDbType.Varchar2).Value = curDate;

                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            while (await reader.ReadAsync())
                            {
                                response.Rows.Add(new UpcomingPayments20MItem
                                {
                                    DocNo = GetString(reader, "doc_no"),
                                    Payee = GetString(reader, "Payee"),
                                    CurCd = GetString(reader, "cur_cd"),
                                    NonTaxabl = GetNullableDecimal(reader, "non_taxabl"),
                                    DueDt = GetNullableDateTime(reader, "due_dt"),
                                    TranStatus = GetString(reader, "tran_status"),
                                    InvAmt = GetNullableDecimal(reader, "inv_amt"),
                                    DeptId = GetString(reader, "dept_id"),
                                    CctName = GetString(reader, "CCT_NAME")
                                });
                            }
                        }
                    }

                    using (var cmdChart = new OracleCommand(ChartQuery, conn))
                    {
                        cmdChart.CommandType = CommandType.Text;
                        cmdChart.CommandTimeout = 180;

                        using (var reader = await cmdChart.ExecuteReaderAsync())
                        {
                            while (await reader.ReadAsync())
                            {
                                decimal actual = GetNullableDecimal(reader, "ACTUAL") ?? 0m;
                                decimal forecast = GetNullableDecimal(reader, "FORECAST") ?? 0m;
                                response.BusinessUnitChart.Add(new BusinessUnitExpenditureItem
                                {
                                    CompNm = GetString(reader, "COMP_NM") ?? "",
                                    Actual = actual,
                                    Forecast = forecast,
                                    Variance = actual - forecast
                                });
                            }
                        }
                    }
                }

                return response;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "UpcomingPayments20MDAL.GetReportAsync failed for curDate={CurDate}", curDate);
                throw new Exception($"Failed to retrieve Upcoming Payments > 20 Millions Report: {ex.Message}", ex);
            }
        }

        private static string GetString(IDataRecord reader, string columnName)
        {
            int idx = reader.GetOrdinal(columnName);
            return reader.IsDBNull(idx) ? null : reader.GetValue(idx)?.ToString()?.Trim();
        }

        private static decimal? GetNullableDecimal(IDataRecord reader, string columnName)
        {
            int idx = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(idx)) return null;
            return Convert.ToDecimal(reader.GetValue(idx));
        }

        private static DateTime? GetNullableDateTime(IDataRecord reader, string columnName)
        {
            int idx = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(idx)) return null;
            return Convert.ToDateTime(reader.GetValue(idx));
        }
    }
}
