using System.Configuration;
using MISReports_Api.Models;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Text;

namespace MISReports_Api.DAL
{
    /// <summary>Thrown for a request that cannot be applied (no such document, no role, ...).</summary>
    public class StatusChangeException : Exception
    {
        public StatusChangeException(string message) : base(message) { }
    }

    /// <summary>
    /// ASD Error Fix screens. Each fix runs its UPDATE and records the change in
    /// ASD_FIX in one transaction: if either fails, nothing is saved.
    /// The text keys in these tables are blank-padded CHAR columns, so they are bound
    /// as OracleDbType.Char (a VARCHAR2 bind would not match the padded values).
    /// </summary>
    public class StatusChangeDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        /// <summary>
        /// The only tables the Status Change screen may update. A table name cannot be
        /// a bind variable, so the SQL is chosen from this fixed list and never built
        /// from the request text.
        /// </summary>
        private static readonly Dictionary<string, string> UpdateSqlByTable =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["CBPMTHTT"] = "UPDATE CBPMTHTT SET status = :status WHERE doc_no = :document_no",
                ["CBPMTHMT"] = "UPDATE CBPMTHMT SET status = :status WHERE doc_no = :document_no",
                ["GLVOCHMT"] = "UPDATE GLVOCHMT SET status = :status WHERE doc_no = :document_no",
                ["GLVOCHTT"] = "UPDATE GLVOCHTT SET status = :status WHERE doc_no = :document_no",
                ["INTRHMT"]  = "UPDATE INTRHMT SET status = :status WHERE doc_no = :document_no",
            };

        /// <summary>The only tables the PCTRXDTT / PCTRXDMT revision no. screen may update.</summary>
        private static readonly Dictionary<string, string> RevNoSqlByTable =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["PCTRXDTT"] = "UPDATE PCTRXDTT SET rev_no = :revision_no WHERE doc_no = :document_no AND seq_no = :sequence_no",
                ["PCTRXDMT"] = "UPDATE PCTRXDMT SET rev_no = :revision_no WHERE doc_no = :document_no AND seq_no = :sequence_no",
            };

        public static bool IsAllowedRevNoTable(string tableName) =>
            !string.IsNullOrWhiteSpace(tableName) && RevNoSqlByTable.ContainsKey(tableName.Trim());

        public static IReadOnlyCollection<string> AllowedTables => UpdateSqlByTable.Keys;

        public static bool IsAllowedTable(string tableName) =>
            !string.IsNullOrWhiteSpace(tableName) && UpdateSqlByTable.ContainsKey(tableName.Trim());

        private readonly string _connectionString;

        public StatusChangeDAL()
        {
            ConnectionStringSettings settings = ConfigurationManager.ConnectionStrings["HQOracle"];
            if (settings == null || string.IsNullOrWhiteSpace(settings.ConnectionString))
                throw new ConfigurationErrorsException("The 'HQOracle' connection string is missing or empty.");
            _connectionString = settings.ConnectionString;
        }

        /// <summary>Status Change: UPDATE {table} SET status WHERE doc_no.</summary>
        public StatusChangeResult ChangeStatus(int asdNo, string tableName, string documentNo, int status, string pfNo)
        {
            string table = tableName.Trim().ToUpperInvariant();
            string updateSql = UpdateSqlByTable[table];

            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"Status Change: {table} {documentNo} status={status}",
                $"Document {documentNo} was not found in {table}. Nothing was changed.",
                (conn, tx) =>
                {
                    using (var cmd = new OracleCommand(updateSql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("status", OracleDbType.Int32).Value = status;
                        cmd.Parameters.Add("document_no", OracleDbType.Char).Value = documentNo;
                        return cmd.ExecuteNonQuery();
                    }
                });

            logger.Info("ASD status change: asdNo={asdNo}, table={table}, docNo={docNo}, status={status}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, table, documentNo, status, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new StatusChangeResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                TableName = table,
                DocumentNo = documentNo,
                Status = status,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>Update INWRHMTM table status: one material/cost center/warehouse/grade row.</summary>
        public InwrhmtmStatusResult ChangeInwrhmtmStatus(int asdNo, int changeStatus,
            string materialCode, string costCenter, string warehouse, string gradeCode, string pfNo)
        {
            const string sql = @"
UPDATE INWRHMTM SET status = :change_status
 WHERE mat_cd = :mat_code
   AND dept_id = :costcenter
   AND wrh_cd = :ware_house
   AND grade_cd = :grade_cd";

            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"INWRHMTM status={changeStatus}: {materialCode}/{costCenter}/{warehouse}/{gradeCode}",
                $"No INWRHMTM record has material {materialCode}, cost center {costCenter}, warehouse {warehouse} and grade {gradeCode}. Nothing was changed.",
                (conn, tx) =>
                {
                    using (var cmd = new OracleCommand(sql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("change_status", OracleDbType.Int32).Value = changeStatus;
                        cmd.Parameters.Add("mat_code", OracleDbType.Char).Value = materialCode;
                        cmd.Parameters.Add("costcenter", OracleDbType.Char).Value = costCenter;
                        cmd.Parameters.Add("ware_house", OracleDbType.Char).Value = warehouse;
                        cmd.Parameters.Add("grade_cd", OracleDbType.Char).Value = gradeCode;
                        return cmd.ExecuteNonQuery();
                    }
                });

            logger.Info("ASD INWRHMTM status change: asdNo={asdNo}, mat={mat}, dept={dept}, wrh={wrh}, grade={grade}, status={to}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, materialCode, costCenter, warehouse, gradeCode, changeStatus, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new InwrhmtmStatusResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                MaterialCode = materialCode,
                CostCenter = costCenter,
                Warehouse = warehouse,
                GradeCode = gradeCode,
                ChangeStatus = changeStatus,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>Change FIFO warehouse code: set INISSDMT.WRH_CD for one document.</summary>
        public FifoWarehouseResult ChangeFifoWarehouse(int asdNo, string warehouse, string documentNo, string pfNo)
        {
            const string sql = "UPDATE INISSDMT SET wrh_cd = :warehouse WHERE doc_no = :document_no";

            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"FIFO warehouse: INISSDMT {documentNo} wrh={warehouse}",
                $"Document {documentNo} was not found in INISSDMT. Nothing was changed.",
                (conn, tx) =>
                {
                    using (var cmd = new OracleCommand(sql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("warehouse", OracleDbType.Char).Value = warehouse;
                        cmd.Parameters.Add("document_no", OracleDbType.Char).Value = documentNo;
                        return cmd.ExecuteNonQuery();
                    }
                });

            logger.Info("ASD FIFO warehouse change: asdNo={asdNo}, docNo={docNo}, wrh={wrh}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, documentNo, warehouse, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new FifoWarehouseResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                Warehouse = warehouse,
                DocumentNo = documentNo,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>Update INTRHMT RC From: set INTRHMT.RC_FROM for one document.</summary>
        public IntrhmtRcFromResult ChangeIntrhmtRcFrom(int asdNo, long rcFrom, string documentNo, string pfNo)
        {
            const string sql = "UPDATE INTRHMT SET rc_from = :rc_from WHERE doc_no = :doc_no";

            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"RC-From: INTRHMT {documentNo} rc_from={rcFrom}",
                $"Document {documentNo} was not found in INTRHMT. Nothing was changed.",
                (conn, tx) =>
                {
                    using (var cmd = new OracleCommand(sql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("rc_from", OracleDbType.Int64).Value = rcFrom;
                        cmd.Parameters.Add("doc_no", OracleDbType.Char).Value = documentNo;
                        return cmd.ExecuteNonQuery();
                    }
                });

            logger.Info("ASD INTRHMT rc_from change: asdNo={asdNo}, docNo={docNo}, rcFrom={rcFrom}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, documentNo, rcFrom, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new IntrhmtRcFromResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                RcFrom = rcFrom,
                DocumentNo = documentNo,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>Update GLTRNSIT table gen: set GLTRNSIT.GEN for one document.</summary>
        public GltrnsitGenResult ChangeGltrnsitGen(int asdNo, string gen, string documentNo, string pfNo)
        {
            const string sql = "UPDATE GLTRNSIT SET gen = :gen WHERE doc_no = :doc_no";

            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"Gen: GLTRNSIT {documentNo} gen={gen}",
                $"Document {documentNo} was not found in GLTRNSIT. Nothing was changed.",
                (conn, tx) =>
                {
                    using (var cmd = new OracleCommand(sql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("gen", OracleDbType.Char).Value = gen;
                        cmd.Parameters.Add("doc_no", OracleDbType.Char).Value = documentNo;
                        return cmd.ExecuteNonQuery();
                    }
                });

            logger.Info("ASD GLTRNSIT gen change: asdNo={asdNo}, docNo={docNo}, gen={gen}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, documentNo, gen, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new GltrnsitGenResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                Gen = gen,
                DocumentNo = documentNo,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>Update INTRHMT table sub account and exp code: set EXP_CD and SUB_AC for one document.</summary>
        public IntrhmtExpSubAcResult ChangeIntrhmtExpSubAc(int asdNo, string expCode, string subAccount, string documentNo, string pfNo)
        {
            const string sql = "UPDATE INTRHMT SET exp_cd = :exp_cd, sub_ac = :sub_ac WHERE doc_no = :doc_no";

            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"Exp/sub a/c: INTRHMT {documentNo} exp={expCode} sub={subAccount}",
                $"Document {documentNo} was not found in INTRHMT. Nothing was changed.",
                (conn, tx) =>
                {
                    using (var cmd = new OracleCommand(sql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("exp_cd", OracleDbType.Varchar2).Value = expCode;
                        cmd.Parameters.Add("sub_ac", OracleDbType.Varchar2).Value = subAccount;
                        // doc_no is a blank-padded CHAR column: bind as CHAR so the comparison matches.
                        cmd.Parameters.Add("doc_no", OracleDbType.Char).Value = documentNo;
                        return cmd.ExecuteNonQuery();
                    }
                });

            logger.Info("ASD INTRHMT exp/sub change: asdNo={asdNo}, docNo={docNo}, expCd={exp}, subAc={sub}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, documentNo, expCode, subAccount, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new IntrhmtExpSubAcResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                ExpCode = expCode,
                SubAccount = subAccount,
                DocumentNo = documentNo,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>Update table PCTRXDTT / PCTRXDMT revision no.: set REV_NO for one document line.</summary>
        public PctrxRevNoResult ChangePctrxRevNo(int asdNo, string tableName, decimal revisionNo, string documentNo, int sequenceNo, string pfNo)
        {
            string table = tableName.Trim().ToUpperInvariant();
            string updateSql = RevNoSqlByTable[table];

            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"Rev no: {table} {documentNo}/{sequenceNo} rev={revisionNo:0}",
                $"Document {documentNo} with sequence no. {sequenceNo} was not found in {table}. Nothing was changed.",
                (conn, tx) =>
                {
                    using (var cmd = new OracleCommand(updateSql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("revision_no", OracleDbType.Decimal).Value = revisionNo;
                        cmd.Parameters.Add("document_no", OracleDbType.Char).Value = documentNo;
                        cmd.Parameters.Add("sequence_no", OracleDbType.Int32).Value = sequenceNo;
                        return cmd.ExecuteNonQuery();
                    }
                });

            string revText = revisionNo.ToString(System.Globalization.CultureInfo.InvariantCulture);
            logger.Info("ASD PCTRX rev_no change: asdNo={asdNo}, table={table}, docNo={docNo}, seqNo={seq}, revNo={rev}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, table, documentNo, sequenceNo, revText, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new PctrxRevNoResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                TableName = table,
                RevisionNo = revText,
                DocumentNo = documentNo,
                SequenceNo = sequenceNo,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>
        /// ASD Error Fix SMC, Cancel Return Cheque in PIV: set PIV_DETAIL.STATUS to 'Q' and clear
        /// PIV_PAYMENT.STATUS for one PIV. Both updates and the ASD_FIX row are one transaction.
        /// </summary>
        public CancelReturnChequePivResult CancelReturnChequePiv(int asdNo, string pivNo, string pfNo)
        {
            const string detailSql = "UPDATE piv_detail SET status = 'Q' WHERE piv_no = :piv_no";
            const string paymentSql = "UPDATE piv_payment SET status = NULL WHERE piv_no = :piv_no";

            int paymentRows = 0;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"Cancel return cheque: PIV {pivNo}",
                $"PIV {pivNo} was not found in PIV_DETAIL. Nothing was changed.",
                (conn, tx) =>
                {
                    int detailRows;
                    using (var cmd = new OracleCommand(detailSql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("piv_no", OracleDbType.Char).Value = pivNo;
                        detailRows = cmd.ExecuteNonQuery();
                    }

                    // No PIV_DETAIL row means no such PIV: stop here, and RunWithAudit rolls back.
                    if (detailRows == 0)
                        return 0;

                    using (var cmd = new OracleCommand(paymentSql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("piv_no", OracleDbType.Char).Value = pivNo;
                        paymentRows = cmd.ExecuteNonQuery();
                    }

                    return detailRows;
                });

            logger.Info("ASD SMC cancel return cheque: asdNo={asdNo}, pivNo={pivNo}, detailRows={detail}, paymentRows={payment}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, pivNo, audit.RowsUpdated, paymentRows, pfNo, audit.UserId, audit.AsdFixId);

            return new CancelReturnChequePivResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                PivNo = pivNo,
                DetailRowsUpdated = audit.RowsUpdated,
                PaymentRowsUpdated = paymentRows,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>
        /// ASD Error Fix SMC, Correct Cheque No. in PIV: change PIV_PAYMENT.CHEQUE_NO on the
        /// cheque payments (payment mode 'Q') of one PIV that carry the old cheque number.
        /// </summary>
        public CorrectChequeNoPivResult CorrectChequeNoPiv(int asdNo, string pivNo, string oldChequeNo, string correctChequeNo, string pfNo)
        {
            const string sql = @"
UPDATE piv_payment SET cheque_no = :correct_cheque_no
 WHERE piv_no = :piv_no
   AND payment_mode = 'Q'
   AND cheque_no = :old_cheque_no";

            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"Correct cheque no: PIV {pivNo} {oldChequeNo}->{correctChequeNo}",
                $"PIV {pivNo} has no cheque payment with cheque no. {oldChequeNo}. Nothing was changed.",
                (conn, tx) =>
                {
                    using (var cmd = new OracleCommand(sql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("correct_cheque_no", OracleDbType.Varchar2).Value = correctChequeNo;
                        cmd.Parameters.Add("piv_no", OracleDbType.Char).Value = pivNo;
                        cmd.Parameters.Add("old_cheque_no", OracleDbType.Char).Value = oldChequeNo;
                        return cmd.ExecuteNonQuery();
                    }
                });

            logger.Info("ASD SMC correct cheque no: asdNo={asdNo}, pivNo={pivNo}, old={old}, new={new}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, pivNo, oldChequeNo, correctChequeNo, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new CorrectChequeNoPivResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                PivNo = pivNo,
                OldChequeNo = oldChequeNo,
                CorrectChequeNo = correctChequeNo,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>
        /// ASD Error Fix SMC, Cancel PIV: set PIV_DETAIL.STATUS to 'D' for the zero-amount PIVs
        /// in status 'P' with this reference number.
        /// </summary>
        public CancelPivResult CancelPiv(int asdNo, string referenceNo, string pfNo)
        {
            const string sql = @"
UPDATE piv_detail SET status = 'D'
 WHERE reference_no = :ref_no
   AND status = 'P'
   AND piv_amount = 0";

            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"Cancel PIV: ref {referenceNo}",
                $"No PIV with reference no. {referenceNo}, status P and amount 0 was found. Nothing was changed.",
                (conn, tx) =>
                {
                    using (var cmd = new OracleCommand(sql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("ref_no", OracleDbType.Char).Value = referenceNo;
                        return cmd.ExecuteNonQuery();
                    }
                });

            logger.Info("ASD SMC cancel PIV: asdNo={asdNo}, refNo={refNo}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, referenceNo, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new CancelPivResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                ReferenceNo = referenceNo,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>
        /// ASD Error Fix SMC, Cancel Deleted PIV: set PIV_DETAIL.STATUS back to 'A' for the
        /// deleted (status 'D') PIVs with this reference number.
        /// </summary>
        public CancelDeletedPivResult CancelDeletedPiv(int asdNo, string referenceNo, string pfNo)
        {
            const string sql = "UPDATE piv_detail SET status = 'A' WHERE reference_no = :ref_no AND status = 'D'";

            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"Cancel deleted PIV: ref {referenceNo}",
                $"No deleted PIV (status D) with reference no. {referenceNo} was found. Nothing was changed.",
                (conn, tx) =>
                {
                    using (var cmd = new OracleCommand(sql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("ref_no", OracleDbType.Char).Value = referenceNo;
                        return cmd.ExecuteNonQuery();
                    }
                });

            logger.Info("ASD SMC cancel deleted PIV: asdNo={asdNo}, refNo={refNo}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, referenceNo, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new CancelDeletedPivResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                ReferenceNo = referenceNo,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>
        /// ASD Error Fix SMC, Cancel Refund Request PIV: set PIV_DETAIL.STATUS from 'FR' back to 'P'
        /// and delete the PIV's PIV_REFUND rows. Both statements and the ASD_FIX row are one transaction.
        /// </summary>
        public CancelRefundRequestPivResult CancelRefundRequestPiv(int asdNo, string pivNo, string pfNo)
        {
            const string detailSql = "UPDATE piv_detail SET status = 'P' WHERE piv_no = :piv_no AND status = 'FR'";
            const string refundSql = "DELETE FROM piv_refund WHERE piv_no = :piv_no";

            int refundRows = 0;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"Cancel refund request: PIV {pivNo}",
                $"PIV {pivNo} has no refund request (status FR) in PIV_DETAIL. Nothing was changed.",
                (conn, tx) =>
                {
                    int detailRows;
                    using (var cmd = new OracleCommand(detailSql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("piv_no", OracleDbType.Char).Value = pivNo;
                        detailRows = cmd.ExecuteNonQuery();
                    }

                    // No PIV_DETAIL row in status FR: stop before deleting anything, and RunWithAudit rolls back.
                    if (detailRows == 0)
                        return 0;

                    using (var cmd = new OracleCommand(refundSql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("piv_no", OracleDbType.Char).Value = pivNo;
                        refundRows = cmd.ExecuteNonQuery();
                    }

                    return detailRows;
                });

            logger.Info("ASD SMC cancel refund request: asdNo={asdNo}, pivNo={pivNo}, detailRows={detail}, refundRowsDeleted={refund}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, pivNo, audit.RowsUpdated, refundRows, pfNo, audit.UserId, audit.AsdFixId);

            return new CancelRefundRequestPivResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                PivNo = pivNo,
                DetailRowsUpdated = audit.RowsUpdated,
                RefundRowsDeleted = refundRows,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>
        /// ASD Error Fix - SMC, Estimate Status Change: set STATUS in DASHBOARD and PCESTHTT for one estimate.
        /// Both updates and the ASD_FIX row are one transaction. The estimate must exist in PCESTHTT;
        /// a missing DASHBOARD row is allowed.
        /// </summary>
        public EstimateStatusChangeResult EstimateStatusChange(int asdNo, string status, string estimateNo, string pfNo)
        {
            const string dashboardSql = "UPDATE dashboard SET status = :status WHERE estimate_no = :estimate_no";
            const string pcesthttSql = "UPDATE pcesthtt SET status = :status WHERE estimate_no = :estimate_no";

            int dashboardRows = 0;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"Estimate status: {estimateNo} status={status}",
                $"Estimate {estimateNo} was not found in PCESTHTT. Nothing was changed.",
                (conn, tx) =>
                {
                    using (var cmd = new OracleCommand(dashboardSql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("status", OracleDbType.Varchar2).Value = status;
                        cmd.Parameters.Add("estimate_no", OracleDbType.Char).Value = estimateNo;
                        dashboardRows = cmd.ExecuteNonQuery();
                    }

                    // Zero PCESTHTT rows means the estimate does not exist: RunWithAudit rolls both updates back.
                    using (var cmd = new OracleCommand(pcesthttSql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("status", OracleDbType.Varchar2).Value = status;
                        cmd.Parameters.Add("estimate_no", OracleDbType.Char).Value = estimateNo;
                        return cmd.ExecuteNonQuery();
                    }
                });

            logger.Info("ASD SMC estimate status change: asdNo={asdNo}, estimateNo={estimateNo}, status={status}, dashboardRows={dash}, pcesthttRows={pce}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, estimateNo, status, dashboardRows, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new EstimateStatusChangeResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                EstimateNo = estimateNo,
                Status = status,
                DashboardRowsUpdated = dashboardRows,
                PcesthttRowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>
        /// ASD Error Fix - SMC, Job Status Change: set STATUS to 57 in PCESTHMT (by PROJECT_NO) and
        /// DASHBOARD (by JOB_NO). Both updates and the ASD_FIX row are one transaction. The job must
        /// exist in PCESTHMT; a missing DASHBOARD row is allowed.
        /// </summary>
        public JobStatusChangeResult JobStatusChange(int asdNo, string projectNo, string pfNo)
        {
            const int jobStatus = 57;
            const string pcesthmtSql = "UPDATE pcesthmt SET status = 57 WHERE project_no = :project_no";
            const string dashboardSql = "UPDATE dashboard SET status = 57 WHERE job_no = :project_no";

            int dashboardRows = 0;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"Job status: {projectNo} status=57",
                $"Project {projectNo} was not found in PCESTHMT. Nothing was changed.",
                (conn, tx) =>
                {
                    int pcesthmtRows;
                    using (var cmd = new OracleCommand(pcesthmtSql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("project_no", OracleDbType.Char).Value = projectNo;
                        pcesthmtRows = cmd.ExecuteNonQuery();
                    }

                    // Job not in PCESTHMT: stop before touching DASHBOARD, and RunWithAudit rolls back.
                    if (pcesthmtRows == 0)
                        return 0;

                    using (var cmd = new OracleCommand(dashboardSql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("project_no", OracleDbType.Char).Value = projectNo;
                        dashboardRows = cmd.ExecuteNonQuery();
                    }

                    return pcesthmtRows;
                });

            logger.Info("ASD SMC job status change: asdNo={asdNo}, projectNo={projectNo}, pcesthmtRows={pce}, dashboardRows={dash}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, projectNo, audit.RowsUpdated, dashboardRows, pfNo, audit.UserId, audit.AsdFixId);

            return new JobStatusChangeResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                ProjectNo = projectNo,
                Status = jobStatus,
                PcesthmtRowsUpdated = audit.RowsUpdated,
                DashboardRowsUpdated = dashboardRows,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>
        /// ASD Error Fix - SMC, Update User Level: set SAUSERM.USER_LEVEL for one user,
        /// and log the change in ASD_FIX, in one transaction.
        /// </summary>
        public UpdateUserLevelResult UpdateUserLevel(int asdNo, string accountUserId, string level, string pfNo)
        {
            const string sql = "UPDATE sauserm SET user_level = :user_level WHERE user_id = :user_id";

            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"User level: {accountUserId} level={level}",
                $"User {accountUserId} was not found in SAUSERM. Nothing was changed.",
                (conn, tx) =>
                {
                    using (var cmd = new OracleCommand(sql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("user_level", OracleDbType.Varchar2).Value = level;
                        cmd.Parameters.Add("user_id", OracleDbType.Char).Value = accountUserId;
                        return cmd.ExecuteNonQuery();
                    }
                });

            logger.Info("ASD SMC update user level: asdNo={asdNo}, accountUserId={account}, level={level}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, accountUserId, level, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new UpdateUserLevelResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                AccountUserId = accountUserId,
                Level = level,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>
        /// ASD Error Fix - SMC, Delete Job No: delete the estimate's job (PCESTHMT row in status 22 and
        /// its PCESTDMT rows), clear APPLICATION_REFERENCE.PROJECTNO, and set PCESTHTT back to status 33
        /// with no project no. All four statements and the ASD_FIX row are one transaction. Nothing runs
        /// after the PCESTHMT delete unless it found a status-22 row.
        /// </summary>
        public DeleteJobNoResult DeleteJobNo(int asdNo, string estimateNo, string pfNo)
        {
            const string pcesthmtSql = "DELETE FROM pcesthmt WHERE estimate_no = :estimate_no AND status = 22";
            const string pcestdmtSql = "DELETE FROM pcestdmt WHERE estimate_no = :estimate_no";
            const string appRefSql = "UPDATE application_reference SET projectno = NULL WHERE application_no = :estimate_no";
            const string pcesthttSql = "UPDATE pcesthtt SET status = 33, project_no = NULL WHERE estimate_no = :estimate_no";

            int pcestdmtRows = 0, appRefRows = 0, pcesthttRows = 0;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"Delete job no: estimate {estimateNo}",
                $"Estimate {estimateNo} has no job in PCESTHMT with status 22. Nothing was changed.",
                (conn, tx) =>
                {
                    int Run(string sql)
                    {
                        using (var cmd = new OracleCommand(sql, conn))
                        {
                            cmd.BindByName = true;
                            cmd.Transaction = tx;
                            cmd.Parameters.Add("estimate_no", OracleDbType.Char).Value = estimateNo;
                            return cmd.ExecuteNonQuery();
                        }
                    }

                    int pcesthmtRows = Run(pcesthmtSql);

                    // No status-22 job: stop before changing anything else, and RunWithAudit rolls back.
                    if (pcesthmtRows == 0)
                        return 0;

                    pcestdmtRows = Run(pcestdmtSql);
                    appRefRows = Run(appRefSql);
                    pcesthttRows = Run(pcesthttSql);
                    return pcesthmtRows;
                });

            logger.Info("ASD SMC delete job no: asdNo={asdNo}, estimateNo={estimateNo}, pcesthmtDeleted={hmt}, pcestdmtDeleted={dmt}, appRefUpdated={appRef}, pcesthttUpdated={htt}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, estimateNo, audit.RowsUpdated, pcestdmtRows, appRefRows, pcesthttRows, pfNo, audit.UserId, audit.AsdFixId);

            return new DeleteJobNoResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                EstimateNo = estimateNo,
                PcesthmtRowsDeleted = audit.RowsUpdated,
                PcestdmtRowsDeleted = pcestdmtRows,
                ApplicationReferenceRowsUpdated = appRefRows,
                PcesthttRowsUpdated = pcesthttRows,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>
        /// ASD Error Fix - SMC, Update Category Code: set PCESTHTT.CAT_CD for one estimate,
        /// and log the change in ASD_FIX, in one transaction.
        /// </summary>
        public UpdateCategoryCodeResult UpdateCategoryCode(int asdNo, string categoryCode, string estimateNo, string pfNo)
        {
            const string sql = "UPDATE pcesthtt SET cat_cd = :cat_code WHERE estimate_no = :estimate_no";

            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"Category code: {estimateNo} cat_cd={categoryCode}",
                $"Estimate {estimateNo} was not found in PCESTHTT. Nothing was changed.",
                (conn, tx) =>
                {
                    using (var cmd = new OracleCommand(sql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("cat_code", OracleDbType.Varchar2).Value = categoryCode;
                        cmd.Parameters.Add("estimate_no", OracleDbType.Char).Value = estimateNo;
                        return cmd.ExecuteNonQuery();
                    }
                });

            logger.Info("ASD SMC update category code: asdNo={asdNo}, estimateNo={estimateNo}, catCode={cat}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, estimateNo, categoryCode, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new UpdateCategoryCodeResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                EstimateNo = estimateNo,
                CategoryCode = categoryCode,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        private class AsdFixAudit
        {
            public int AsdFixId;
            public string UserId;
            public int RowsUpdated;
        }

        /// <summary>Size of ASD_FIX.MESSAGE (VARCHAR2(50)). Change this if the column is widened.</summary>
        private const int AuditMessageMaxBytes = 50;

        /// <summary>
        /// Shortens a trace message to fit ASD_FIX.MESSAGE, ending with "..." when it was cut.
        /// Counts UTF-8 bytes, so it also fits a byte-sized column when the text is not plain ASCII.
        /// </summary>
        private static string FitAuditMessage(string message)
        {
            string text = string.IsNullOrWhiteSpace(message) ? "ASD fix" : message.Trim();
            if (Encoding.UTF8.GetByteCount(text) <= AuditMessageMaxBytes)
                return text;

            const string ellipsis = "...";
            int length = text.Length;
            while (length > 0 && Encoding.UTF8.GetByteCount(text.Substring(0, length)) + ellipsis.Length > AuditMessageMaxBytes)
                length--;
            // Do not cut between the two halves of a surrogate pair.
            if (length > 0 && char.IsHighSurrogate(text[length - 1]))
                length--;
            return text.Substring(0, length) + ellipsis;
        }

        /// <summary>
        /// Runs one ASD fix in a transaction: looks up the user's role, runs the update
        /// (which returns the rows it changed), and records the change in ASD_FIX.
        /// Zero rows changed, or any error, rolls everything back.
        /// <paramref name="message"/> says what the fix changed and is stored in ASD_FIX.MESSAGE
        /// as a trace, shortened to fit the column if needed.
        /// </summary>
        private AsdFixAudit RunWithAudit(int asdNo, string pfNo, string message, string notFoundMessage,
            Func<OracleConnection, OracleTransaction, int> runUpdate)
        {
            using (var conn = new OracleConnection(_connectionString))
            {
                conn.Open();
                using (OracleTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        // USER_ID is the user's MIS role, looked up here rather than taken from the request.
                        string roleId;
                        using (var cmd = new OracleCommand(
                            "SELECT UPPER(TRIM(roleid)) FROM rep_role_new WHERE TRIM(epf_no) = :epf_no AND ROWNUM = 1", conn))
                        {
                            cmd.BindByName = true;
                            cmd.Transaction = tx;
                            cmd.Parameters.Add("epf_no", OracleDbType.Varchar2).Value = pfNo;
                            roleId = Convert.ToString(cmd.ExecuteScalar())?.Trim();
                        }
                        if (string.IsNullOrEmpty(roleId))
                            throw new StatusChangeException($"No MIS role is assigned to EPF {pfNo}. The status was not changed.");
                        if (roleId.Length > 10)
                            roleId = roleId.Substring(0, 10); // ASD_FIX.USER_ID is CHAR(10)

                        int rowsUpdated = runUpdate(conn, tx);
                        if (rowsUpdated == 0)
                            throw new StatusChangeException(notFoundMessage);

                        int asdFixId;
                        // From a sequence, so two fixes saved at the same moment never get the same ID.
                        using (var cmd = new OracleCommand("SELECT asd_fix_id_seq.NEXTVAL FROM dual", conn))
                        {
                            cmd.Transaction = tx;
                            asdFixId = Convert.ToInt32(cmd.ExecuteScalar());
                        }

                        using (var cmd = new OracleCommand(@"
INSERT INTO asd_fix (asd_fix_id, asd_no, pfno, user_id, add_date, message)
VALUES (:asd_fix_id, :asd_no, :pfno, :user_id, SYSDATE, :message)", conn))
                        {
                            cmd.BindByName = true;
                            cmd.Transaction = tx;
                            cmd.Parameters.Add("asd_fix_id", OracleDbType.Int32).Value = asdFixId;
                            cmd.Parameters.Add("asd_no", OracleDbType.Int32).Value = asdNo;
                            cmd.Parameters.Add("pfno", OracleDbType.Char).Value = pfNo;
                            cmd.Parameters.Add("user_id", OracleDbType.Char).Value = roleId;
                            cmd.Parameters.Add("message", OracleDbType.Varchar2).Value = FitAuditMessage(message);
                            cmd.ExecuteNonQuery();
                        }

                        tx.Commit();
                        return new AsdFixAudit { AsdFixId = asdFixId, UserId = roleId, RowsUpdated = rowsUpdated };
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }
    }
}
