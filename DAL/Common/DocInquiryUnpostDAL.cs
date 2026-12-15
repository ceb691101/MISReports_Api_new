using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using Oracle.ManagedDataAccess.Client;
using MISReports_Api.Models.Accounts;

namespace MISReports_Api.DAL
{
    public class DocInquiryUnpostDAL
    {
        private readonly string _connectionString;

        public DocInquiryUnpostDAL()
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

        // fromDate / toDate: yyyy/MM/dd (inclusive)
        public List<DocInquiryUnpostModel> GetDocInquiryUnpost(string fromDate, string toDate, string costCtr)
        {
            if (string.IsNullOrWhiteSpace(costCtr))
                throw new ArgumentException("Cost center is required.", nameof(costCtr));

            const string query = @"
SELECT 'Inventory' AS Category, doc_no, doc_pf, trx_dt AS doc_dt, ent_by, modi_by,
       (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS cct_name,
       (CASE WHEN status = 1 THEN 'New'
             WHEN status = 2 THEN 'Confirmed Record'
             WHEN status = 3 THEN 'Send for 1st. Approval'
             WHEN status = 8 THEN 'Rejected'
             ELSE NULL END) AS transtatus
FROM   intrhmt
WHERE  status IN (1,2,3,8)
  AND  dept_id = :costctr
  AND  trx_dt >= TO_DATE(:fromdate,'yyyy/mm/dd')
  AND  trx_dt <  TO_DATE(:todate,'yyyy/mm/dd') + 1
UNION ALL
SELECT 'Cash Book- Temporary Transcation' AS Category, doc_no, doc_pf, doc_dt, ent_by, modi_by,
       (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS cct_name,
       (CASE WHEN status = 1 THEN 'New Record'
             WHEN status = 2 THEN 'Send for 1st. Approval'
             WHEN status = 4 THEN 'Rejected'
             WHEN status = 6 THEN 'Send for second approval'
             WHEN status = 7 THEN 'Approved Once'
             WHEN status = 8 THEN 'Printed '
             ELSE NULL END) AS transtatus
FROM   cbpmthtt
WHERE  NOT (status = 0 OR status = 3 OR status = 9)
  AND  dept_id = :costctr
  AND  doc_dt >= TO_DATE(:fromdate,'yyyy/mm/dd')
  AND  doc_dt <  TO_DATE(:todate,'yyyy/mm/dd') + 1
UNION ALL
SELECT DISTINCT 'Project Costing' AS Category, T1.doc_no AS doc_no, T1.doc_pf AS doc_pf,
       T1.doc_dt AS doc_dt, T1.ent_by AS ent_by, T1.modi_by AS modi_by,
       (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS cct_name,
       (CASE WHEN T1.status = 1 THEN 'Job not updated' ELSE NULL END) AS transtatus
FROM   pctrxhmt T1
WHERE  T1.status = 1
  AND  T1.dept_id = :costctr
  AND  T1.doc_dt >= TO_DATE(:fromdate,'yyyy/mm/dd')
  AND  T1.doc_dt <  TO_DATE(:todate,'yyyy/mm/dd') + 1
UNION ALL
SELECT 'Material  Requisition' AS Category, doc_no, doc_pf, req_dt AS doc_dt, ent_by, modi_by,
       (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS cct_name,
       (CASE WHEN status = 4 THEN 'Issue Generated'
             WHEN status = 6 THEN 'Issue Posting'
             WHEN status = 7 THEN 'Requisition Confirm '
             WHEN status = 9 THEN 'Posted Cancellation '
             ELSE NULL END) AS transtatus
FROM   mtreqhmt
WHERE  status NOT IN (1,2,3,8)
  AND  dept_id = :costctr
  AND  req_dt >= TO_DATE(:fromdate,'yyyy/mm/dd')
  AND  req_dt <  TO_DATE(:todate,'yyyy/mm/dd') + 1
UNION ALL
SELECT 'Cheque - Temporary Transcation' AS Category, chq_run AS doc_no, doc_pf, run_dt AS doc_dt,
       run_by AS ent_by, modi_by,
       (SELECT dept_nm FROM gldeptm WHERE dept_id = :costctr) AS cct_name,
       (CASE WHEN status = 1 THEN 'Create Payment Plan'
             WHEN status = 3 THEN 'Print PP Final report'
             WHEN status = 4 THEN 'Edit Payment  Plan'
             WHEN status = 4 THEN 'Rejected'
             WHEN status = 6 THEN 'Send for second approval'
             WHEN status = 5 THEN 'Send  PP for Approval'
             ELSE NULL END) AS transtatus
FROM   cbchqhtt
WHERE  NOT (status = 0)
  AND  dept_id = :costctr
  AND  run_dt >= TO_DATE(:fromdate,'yyyy/mm/dd')
  AND  run_dt <  TO_DATE(:todate,'yyyy/mm/dd') + 1
ORDER BY 1, doc_pf, doc_no, doc_dt";

            var result = new List<DocInquiryUnpostModel>();

            using (var conn = new OracleConnection(_connectionString))
            using (var cmd = new OracleCommand(query, conn))
            {
                cmd.CommandType = CommandType.Text;
                cmd.BindByName = true;
                // CHAR bind => blank-padded comparison, same as the literal the original report used
                cmd.Parameters.Add("costctr", OracleDbType.Char).Value = costCtr.Trim();
                cmd.Parameters.Add("fromdate", OracleDbType.Varchar2).Value = fromDate;
                cmd.Parameters.Add("todate", OracleDbType.Varchar2).Value = toDate;

                conn.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        int di = r.GetOrdinal("DOC_DT");
                        result.Add(new DocInquiryUnpostModel
                        {
                            Category = GetString(r, "CATEGORY"),
                            DocNo = GetString(r, "DOC_NO"),
                            DocPf = GetString(r, "DOC_PF"),
                            DocDt = r.IsDBNull(di) ? (DateTime?)null : r.GetDateTime(di),
                            EntBy = GetString(r, "ENT_BY"),
                            ModiBy = GetString(r, "MODI_BY"),
                            CctName = GetString(r, "CCT_NAME"),
                            TranStatus = GetString(r, "TRANSTATUS")
                        });
                    }
                }
            }

            return result;
        }
    }
}
