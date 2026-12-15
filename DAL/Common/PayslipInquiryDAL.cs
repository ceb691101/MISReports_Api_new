using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using Oracle.ManagedDataAccess.Client;
using MISReports_Api.Models.Accounts;

namespace MISReports_Api.DAL
{
    public class PayslipInquiryDAL
    {
        private readonly string _connectionString;

        public PayslipInquiryDAL()
        {
            ConnectionStringSettings settings = ConfigurationManager.ConnectionStrings["HQOracle"];
            if (settings == null || string.IsNullOrWhiteSpace(settings.ConnectionString))
                throw new ConfigurationErrorsException("The 'HQOracle' connection string is missing or empty in Web.config.");
            _connectionString = settings.ConnectionString;
        }

        private static string GetString(OracleDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? null : Convert.ToString(r.GetValue(i)).Trim();
        }

        private static DateTime? GetDate(OracleDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? (DateTime?)null : r.GetDateTime(i);
        }

        public List<PayslipInquiryModel> GetPayslipInquiry(string paySlip)
        {
            if (string.IsNullOrWhiteSpace(paySlip))
                throw new ArgumentException("Pay slip document number is required.", nameof(paySlip));

            const string query = @"
SELECT DISTINCT c.doc_pf,
       C.doc_dt,
       C.non_taxabl,
       C.doc_no,
       c.ent_by,
       c.ent_dt,
       (CASE WHEN c.status IN (1) THEN '' ELSE c.modi_by END) AS modi_by,
       (CASE WHEN c.status IN (1) THEN '' ELSE TO_CHAR(modi_dt,'yyyy/mm/dd') END) AS modi_dt,
       (CASE WHEN c.status IN (1) THEN ''
             WHEN c.status IN (2) THEN '** To be Approved by  ' || c.apprv_uid1
             ELSE c.apprv_uid1 END) AS apprv_uid1,
       (CASE WHEN c.status IN (1,2) THEN '' ELSE TO_CHAR(c.appr_dt,'yyyy/mm/dd') END) AS appr_dt1,
       (CASE WHEN C.status = 1 THEN 'New'
             WHEN C.status = 2 THEN 'Send for Approval'
             WHEN C.status = 3 THEN 'Approved'
             WHEN C.status = 4 THEN 'Transfer to GL'
             WHEN C.status = 6 THEN 'To be cancelled'
             WHEN C.status = 5 THEN 'Cancelled  Record'
             WHEN C.status = 7 THEN 'Payment Plan generated '
             WHEN C.status = 8 THEN 'PP'
             ELSE NULL END) AS transtatus,
       C.payee,
       TO_CHAR(A.chq_dt,'yyyy/mm/dd') AS chq_dt,
       A.chq_no,
       A.chq_run AS pymt_docno,
       (SELECT CASE WHEN B.status = 1 THEN 'Approved  Payment Plan'
                    WHEN B.status = 3 THEN 'Cheque printed'
                    WHEN B.status = 5 THEN 'Transfer to GL'
                    WHEN B.status = 7 THEN 'Cheque assignment Report'
                    WHEN B.status = 8 THEN 'Confirmation'
                    ELSE NULL END
        FROM cbchqhmt B WHERE TRIM(A.chq_run) = TRIM(B.chq_run)
        UNION ALL
        SELECT CASE WHEN B.status = 1 THEN 'Create Payment Plan'
                    WHEN B.status = 3 THEN 'Print PP Final report'
                    WHEN B.status = 4 THEN 'Edit Payment  Plan'
                    WHEN B.status = 4 THEN 'Rejected'
                    WHEN B.status = 6 THEN 'Send for second approval'
                    WHEN B.status = 5 THEN 'Send  PP for Approval'
                    ELSE NULL END
        FROM cbchqhtt B WHERE TRIM(A.chq_run) = TRIM(B.chq_run) AND NOT (B.status = 0)) AS pp_status,
       c.remarks
FROM   (cbpmthmt C LEFT OUTER JOIN cbchqdmt A
        ON  A.pymt_docpf = C.doc_pf
        AND A.pymt_docno = C.doc_no
        AND TRIM(A.chq_run) = TRIM(C.chq_run)
        AND TRIM(A.chq_no)  = TRIM(C.chq_no))
WHERE  C.doc_no = :payslip

UNION ALL

SELECT DISTINCT doc_pf,
       doc_dt,
       non_taxabl,
       doc_no,
       ent_by,
       ent_dt,
       (CASE WHEN status IN (1) THEN '' ELSE modi_by END) AS modi_by,
       (CASE WHEN status IN (1) THEN '' ELSE TO_CHAR(modi_dt,'yyyy/mm/dd') END) AS modi_dt,
       (CASE WHEN status IN (1,2) THEN '' ELSE apprv_uid1 END) AS apprv_uid1,
       (CASE WHEN status IN (1,2) THEN '' ELSE TO_CHAR(appr_dt,'yyyy/mm/dd') END) AS appr_dt1,
       (CASE WHEN status = 1 THEN 'New Record'
             WHEN status = 2 THEN 'Send for 1st. Approval'
             WHEN status = 3 THEN 'Approved'
             WHEN status = 4 THEN 'Rejected'
             WHEN status = 6 THEN 'Send for second approval'
             WHEN status = 7 THEN 'Approved Once'
             WHEN status = 8 THEN 'Printed '
             WHEN status = 9 THEN 'Cancelled'
             ELSE NULL END) AS transtatus,
       payee,
       '' AS chq_dt,
       '' AS chq_no,
       '' AS pymt_docno,
       '' AS pp_status,
       remarks
FROM   cbpmthtt
WHERE  NOT (status = 0)
  AND  doc_no = :payslip
ORDER BY 1, 4";

            var result = new List<PayslipInquiryModel>();

            using (var conn = new OracleConnection(_connectionString))
            using (var cmd = new OracleCommand(query, conn))
            {
                cmd.CommandType = CommandType.Text;
                cmd.BindByName = true;
                // CHAR bind => blank-padded comparison, same as the literal the original report used
                cmd.Parameters.Add("payslip", OracleDbType.Char).Value = paySlip.Trim();

                conn.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        int ni = r.GetOrdinal("NON_TAXABL");
                        result.Add(new PayslipInquiryModel
                        {
                            DocPf = GetString(r, "DOC_PF"),
                            DocDt = GetDate(r, "DOC_DT"),
                            NonTaxabl = r.IsDBNull(ni) ? (decimal?)null : Convert.ToDecimal(r.GetValue(ni)),
                            DocNo = GetString(r, "DOC_NO"),
                            EntBy = GetString(r, "ENT_BY"),
                            EntDt = GetDate(r, "ENT_DT"),
                            ModiBy = GetString(r, "MODI_BY"),
                            ModiDt = GetString(r, "MODI_DT"),
                            ApprvUid1 = GetString(r, "APPRV_UID1"),
                            ApprDt1 = GetString(r, "APPR_DT1"),
                            TranStatus = GetString(r, "TRANSTATUS"),
                            Payee = GetString(r, "PAYEE"),
                            ChqDt = GetString(r, "CHQ_DT"),
                            ChqNo = GetString(r, "CHQ_NO"),
                            PymtDocNo = GetString(r, "PYMT_DOCNO"),
                            PpStatus = GetString(r, "PP_STATUS"),
                            Remarks = GetString(r, "REMARKS")
                        });
                    }
                }
            }

            return result;
        }
    }
}
