using System.Configuration;
using MISReports_Api.Models;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MISReports_Api.DAL
{
    /// <summary>Thrown for a request that cannot be applied (no such document, no role, ...).</summary>
    public class StatusChangeException : Exception
    {
        public StatusChangeException(string message) : base(message) { }
    }

    /// <summary>
    /// ASD Error Fix screens. Each fix reads the values it is about to change (locking those rows),
    /// runs its UPDATE/DELETE, and records what changed (table, previous value, new value) in ASD_FIX,
    /// all in one transaction: if any step fails, nothing is saved.
    /// The text keys in these tables are blank-padded CHAR columns, so they are bound
    /// as OracleDbType.Char (a VARCHAR2 bind would not match the padded values).
    /// </summary>
    public class StatusChangeDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        /// <summary>Shown (and logged) for a column that was NULL before the fix.</summary>
        public const string NotSet = "Not set";

        /// <summary>Shown (and logged) as the previous value when a table had no matching row.</summary>
        public const string NoRecord = "No record";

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

        /// <summary>Reads the current status of the same rows, from the same fixed list of tables.</summary>
        private static readonly Dictionary<string, string> SelectStatusSqlByTable =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["CBPMTHTT"] = "SELECT status FROM CBPMTHTT WHERE doc_no = :document_no FOR UPDATE",
                ["CBPMTHMT"] = "SELECT status FROM CBPMTHMT WHERE doc_no = :document_no FOR UPDATE",
                ["GLVOCHMT"] = "SELECT status FROM GLVOCHMT WHERE doc_no = :document_no FOR UPDATE",
                ["GLVOCHTT"] = "SELECT status FROM GLVOCHTT WHERE doc_no = :document_no FOR UPDATE",
                ["INTRHMT"]  = "SELECT status FROM INTRHMT WHERE doc_no = :document_no FOR UPDATE",
            };

        /// <summary>The only tables the PCTRXDTT / PCTRXDMT revision no. screen may update.</summary>
        private static readonly Dictionary<string, string> RevNoSqlByTable =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["PCTRXDTT"] = "UPDATE PCTRXDTT SET rev_no = :revision_no WHERE doc_no = :document_no AND seq_no = :sequence_no",
                ["PCTRXDMT"] = "UPDATE PCTRXDMT SET rev_no = :revision_no WHERE doc_no = :document_no AND seq_no = :sequence_no",
            };

        private static readonly Dictionary<string, string> SelectRevNoSqlByTable =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["PCTRXDTT"] = "SELECT rev_no FROM PCTRXDTT WHERE doc_no = :document_no AND seq_no = :sequence_no FOR UPDATE",
                ["PCTRXDMT"] = "SELECT rev_no FROM PCTRXDMT WHERE doc_no = :document_no AND seq_no = :sequence_no FOR UPDATE",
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
            string selectSql = SelectStatusSqlByTable[table];
            string updateSql = UpdateSqlByTable[table];

            string previousStatus = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"{table} doc {documentNo}: status {previousStatus} -> {status}",
                $"Document {documentNo} was not found in {table}. Nothing was changed.",
                (conn, tx) =>
                {
                    previousStatus = ReadPrevious(conn, tx, selectSql, P("document_no", OracleDbType.Char, documentNo))[0];
                    return Execute(conn, tx, updateSql,
                        P("status", OracleDbType.Int32, status),
                        P("document_no", OracleDbType.Char, documentNo));
                });

            logger.Info("ASD status change: asdNo={asdNo}, table={table}, docNo={docNo}, status={from}->{status}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, table, documentNo, previousStatus, status, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new StatusChangeResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                TableName = table,
                DocumentNo = documentNo,
                PreviousStatus = previousStatus,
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
            const string where = @"
 WHERE mat_cd = :mat_code
   AND dept_id = :costcenter
   AND wrh_cd = :ware_house
   AND grade_cd = :grade_cd";
            const string selectSql = "SELECT status FROM INWRHMTM" + where + " FOR UPDATE";
            const string updateSql = "UPDATE INWRHMTM SET status = :change_status" + where;

            string previousStatus = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"INWRHMTM mat {materialCode} cc {costCenter} wh {warehouse} grade {gradeCode}: status {previousStatus} -> {changeStatus}",
                $"No INWRHMTM record has material {materialCode}, cost center {costCenter}, warehouse {warehouse} and grade {gradeCode}. Nothing was changed.",
                (conn, tx) =>
                {
                    previousStatus = ReadPrevious(conn, tx, selectSql,
                        P("mat_code", OracleDbType.Char, materialCode),
                        P("costcenter", OracleDbType.Char, costCenter),
                        P("ware_house", OracleDbType.Char, warehouse),
                        P("grade_cd", OracleDbType.Char, gradeCode))[0];
                    return Execute(conn, tx, updateSql,
                        P("change_status", OracleDbType.Int32, changeStatus),
                        P("mat_code", OracleDbType.Char, materialCode),
                        P("costcenter", OracleDbType.Char, costCenter),
                        P("ware_house", OracleDbType.Char, warehouse),
                        P("grade_cd", OracleDbType.Char, gradeCode));
                });

            logger.Info("ASD INWRHMTM status change: asdNo={asdNo}, mat={mat}, dept={dept}, wrh={wrh}, grade={grade}, status={from}->{to}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, materialCode, costCenter, warehouse, gradeCode, previousStatus, changeStatus, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new InwrhmtmStatusResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                MaterialCode = materialCode,
                CostCenter = costCenter,
                Warehouse = warehouse,
                GradeCode = gradeCode,
                PreviousStatus = previousStatus,
                ChangeStatus = changeStatus,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>Change FIFO warehouse code: set INISSDMT.WRH_CD for one document.</summary>
        public FifoWarehouseResult ChangeFifoWarehouse(int asdNo, string warehouse, string documentNo, string pfNo)
        {
            const string selectSql = "SELECT wrh_cd FROM INISSDMT WHERE doc_no = :document_no FOR UPDATE";
            const string updateSql = "UPDATE INISSDMT SET wrh_cd = :warehouse WHERE doc_no = :document_no";

            string previousWarehouse = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"INISSDMT doc {documentNo}: wrh_cd {previousWarehouse} -> {warehouse}",
                $"Document {documentNo} was not found in INISSDMT. Nothing was changed.",
                (conn, tx) =>
                {
                    previousWarehouse = ReadPrevious(conn, tx, selectSql, P("document_no", OracleDbType.Char, documentNo))[0];
                    return Execute(conn, tx, updateSql,
                        P("warehouse", OracleDbType.Char, warehouse),
                        P("document_no", OracleDbType.Char, documentNo));
                });

            logger.Info("ASD FIFO warehouse change: asdNo={asdNo}, docNo={docNo}, wrh={from}->{wrh}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, documentNo, previousWarehouse, warehouse, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new FifoWarehouseResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                PreviousWarehouse = previousWarehouse,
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
            const string selectSql = "SELECT rc_from FROM INTRHMT WHERE doc_no = :doc_no FOR UPDATE";
            const string updateSql = "UPDATE INTRHMT SET rc_from = :rc_from WHERE doc_no = :doc_no";

            string previousRcFrom = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"INTRHMT doc {documentNo}: rc_from {previousRcFrom} -> {rcFrom}",
                $"Document {documentNo} was not found in INTRHMT. Nothing was changed.",
                (conn, tx) =>
                {
                    previousRcFrom = ReadPrevious(conn, tx, selectSql, P("doc_no", OracleDbType.Char, documentNo))[0];
                    return Execute(conn, tx, updateSql,
                        P("rc_from", OracleDbType.Int64, rcFrom),
                        P("doc_no", OracleDbType.Char, documentNo));
                });

            logger.Info("ASD INTRHMT rc_from change: asdNo={asdNo}, docNo={docNo}, rcFrom={from}->{rcFrom}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, documentNo, previousRcFrom, rcFrom, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new IntrhmtRcFromResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                PreviousRcFrom = previousRcFrom,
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
            const string selectSql = "SELECT gen FROM GLTRNSIT WHERE doc_no = :doc_no FOR UPDATE";
            const string updateSql = "UPDATE GLTRNSIT SET gen = :gen WHERE doc_no = :doc_no";

            string previousGen = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"GLTRNSIT doc {documentNo}: gen {previousGen} -> {gen}",
                $"Document {documentNo} was not found in GLTRNSIT. Nothing was changed.",
                (conn, tx) =>
                {
                    previousGen = ReadPrevious(conn, tx, selectSql, P("doc_no", OracleDbType.Char, documentNo))[0];
                    return Execute(conn, tx, updateSql,
                        P("gen", OracleDbType.Char, gen),
                        P("doc_no", OracleDbType.Char, documentNo));
                });

            logger.Info("ASD GLTRNSIT gen change: asdNo={asdNo}, docNo={docNo}, gen={from}->{gen}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, documentNo, previousGen, gen, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new GltrnsitGenResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                PreviousGen = previousGen,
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
            const string selectSql = "SELECT exp_cd, sub_ac FROM INTRHMT WHERE doc_no = :doc_no FOR UPDATE";
            const string updateSql = "UPDATE INTRHMT SET exp_cd = :exp_cd, sub_ac = :sub_ac WHERE doc_no = :doc_no";

            string previousExpCode = NoRecord, previousSubAccount = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"INTRHMT doc {documentNo}: exp_cd {previousExpCode} -> {expCode}, sub_ac {previousSubAccount} -> {subAccount}",
                $"Document {documentNo} was not found in INTRHMT. Nothing was changed.",
                (conn, tx) =>
                {
                    string[] previous = ReadPrevious(conn, tx, selectSql, P("doc_no", OracleDbType.Char, documentNo));
                    previousExpCode = previous[0];
                    previousSubAccount = previous[1];
                    return Execute(conn, tx, updateSql,
                        P("exp_cd", OracleDbType.Varchar2, expCode),
                        P("sub_ac", OracleDbType.Varchar2, subAccount),
                        // doc_no is a blank-padded CHAR column: bind as CHAR so the comparison matches.
                        P("doc_no", OracleDbType.Char, documentNo));
                });

            logger.Info("ASD INTRHMT exp/sub change: asdNo={asdNo}, docNo={docNo}, expCd={fromExp}->{exp}, subAc={fromSub}->{sub}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, documentNo, previousExpCode, expCode, previousSubAccount, subAccount, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new IntrhmtExpSubAcResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                PreviousExpCode = previousExpCode,
                ExpCode = expCode,
                PreviousSubAccount = previousSubAccount,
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
            string selectSql = SelectRevNoSqlByTable[table];
            string updateSql = RevNoSqlByTable[table];
            string revText = revisionNo.ToString(CultureInfo.InvariantCulture);

            string previousRevisionNo = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"{table} doc {documentNo} seq {sequenceNo}: rev_no {previousRevisionNo} -> {revText}",
                $"Document {documentNo} with sequence no. {sequenceNo} was not found in {table}. Nothing was changed.",
                (conn, tx) =>
                {
                    previousRevisionNo = ReadPrevious(conn, tx, selectSql,
                        P("document_no", OracleDbType.Char, documentNo),
                        P("sequence_no", OracleDbType.Int32, sequenceNo))[0];
                    return Execute(conn, tx, updateSql,
                        P("revision_no", OracleDbType.Decimal, revisionNo),
                        P("document_no", OracleDbType.Char, documentNo),
                        P("sequence_no", OracleDbType.Int32, sequenceNo));
                });

            logger.Info("ASD PCTRX rev_no change: asdNo={asdNo}, table={table}, docNo={docNo}, seqNo={seq}, revNo={from}->{rev}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, table, documentNo, sequenceNo, previousRevisionNo, revText, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new PctrxRevNoResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                TableName = table,
                PreviousRevisionNo = previousRevisionNo,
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
            const string selectDetailSql = "SELECT status FROM piv_detail WHERE piv_no = :piv_no FOR UPDATE";
            const string selectPaymentSql = "SELECT status FROM piv_payment WHERE piv_no = :piv_no FOR UPDATE";
            const string detailSql = "UPDATE piv_detail SET status = 'Q' WHERE piv_no = :piv_no";
            const string paymentSql = "UPDATE piv_payment SET status = NULL WHERE piv_no = :piv_no";

            int paymentRows = 0;
            string previousDetailStatus = NoRecord, previousPaymentStatus = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"PIV_DETAIL piv {pivNo}: status {previousDetailStatus} -> Q; PIV_PAYMENT: status {previousPaymentStatus} -> NULL",
                $"PIV {pivNo} was not found in PIV_DETAIL. Nothing was changed.",
                (conn, tx) =>
                {
                    previousDetailStatus = ReadPrevious(conn, tx, selectDetailSql, P("piv_no", OracleDbType.Char, pivNo))[0];
                    int detailRows = Execute(conn, tx, detailSql, P("piv_no", OracleDbType.Char, pivNo));

                    // No PIV_DETAIL row means no such PIV: stop here, and RunWithAudit rolls back.
                    if (detailRows == 0)
                        return 0;

                    previousPaymentStatus = ReadPrevious(conn, tx, selectPaymentSql, P("piv_no", OracleDbType.Char, pivNo))[0];
                    paymentRows = Execute(conn, tx, paymentSql, P("piv_no", OracleDbType.Char, pivNo));
                    return detailRows;
                });

            logger.Info("ASD SMC cancel return cheque: asdNo={asdNo}, pivNo={pivNo}, detailStatus={fromDetail}->Q, paymentStatus={fromPayment}->NULL, detailRows={detail}, paymentRows={payment}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, pivNo, previousDetailStatus, previousPaymentStatus, audit.RowsUpdated, paymentRows, pfNo, audit.UserId, audit.AsdFixId);

            return new CancelReturnChequePivResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                PivNo = pivNo,
                PreviousDetailStatus = previousDetailStatus,
                PreviousPaymentStatus = previousPaymentStatus,
                DetailRowsUpdated = audit.RowsUpdated,
                PaymentRowsUpdated = paymentRows,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>
        /// ASD Error Fix SMC, Correct Cheque No. in PIV: change PIV_PAYMENT.CHEQUE_NO on the
        /// cheque payments (payment mode 'Q') of one PIV that carry the old cheque number.
        /// The previous value is the old cheque number the user entered (the WHERE clause guarantees it).
        /// </summary>
        public CorrectChequeNoPivResult CorrectChequeNoPiv(int asdNo, string pivNo, string oldChequeNo, string correctChequeNo, string pfNo)
        {
            const string sql = @"
UPDATE piv_payment SET cheque_no = :correct_cheque_no
 WHERE piv_no = :piv_no
   AND payment_mode = 'Q'
   AND cheque_no = :old_cheque_no";

            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"PIV_PAYMENT piv {pivNo} mode Q: cheque_no {oldChequeNo} -> {correctChequeNo}",
                $"PIV {pivNo} has no cheque payment with cheque no. {oldChequeNo}. Nothing was changed.",
                (conn, tx) => Execute(conn, tx, sql,
                    P("correct_cheque_no", OracleDbType.Varchar2, correctChequeNo),
                    P("piv_no", OracleDbType.Char, pivNo),
                    P("old_cheque_no", OracleDbType.Char, oldChequeNo)));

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
        /// in status 'P' with this reference number. The previous status is always 'P'.
        /// </summary>
        public CancelPivResult CancelPiv(int asdNo, string referenceNo, string pfNo)
        {
            const string where = @"
 WHERE reference_no = :ref_no
   AND status = 'P'
   AND piv_amount = 0";
            const string selectSql = "SELECT piv_no FROM piv_detail" + where + " FOR UPDATE";
            const string updateSql = "UPDATE piv_detail SET status = 'D'" + where;

            string pivNos = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"PIV_DETAIL ref {referenceNo} amount 0: status P -> D; piv {pivNos}",
                $"No PIV with reference no. {referenceNo}, status P and amount 0 was found. Nothing was changed.",
                (conn, tx) =>
                {
                    pivNos = ReadPrevious(conn, tx, selectSql, P("ref_no", OracleDbType.Char, referenceNo))[0];
                    return Execute(conn, tx, updateSql, P("ref_no", OracleDbType.Char, referenceNo));
                });

            logger.Info("ASD SMC cancel PIV: asdNo={asdNo}, refNo={refNo}, pivNos={pivNos}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, referenceNo, pivNos, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new CancelPivResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                ReferenceNo = referenceNo,
                PivNos = pivNos,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>
        /// ASD Error Fix SMC, Cancel Deleted PIV: set PIV_DETAIL.STATUS back to 'A' for the
        /// deleted (status 'D') PIVs with this reference number. The previous status is always 'D'.
        /// </summary>
        public CancelDeletedPivResult CancelDeletedPiv(int asdNo, string referenceNo, string pfNo)
        {
            const string selectSql = "SELECT piv_no FROM piv_detail WHERE reference_no = :ref_no AND status = 'D' FOR UPDATE";
            const string updateSql = "UPDATE piv_detail SET status = 'A' WHERE reference_no = :ref_no AND status = 'D'";

            string pivNos = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"PIV_DETAIL ref {referenceNo}: status D -> A; piv {pivNos}",
                $"No deleted PIV (status D) with reference no. {referenceNo} was found. Nothing was changed.",
                (conn, tx) =>
                {
                    pivNos = ReadPrevious(conn, tx, selectSql, P("ref_no", OracleDbType.Char, referenceNo))[0];
                    return Execute(conn, tx, updateSql, P("ref_no", OracleDbType.Char, referenceNo));
                });

            logger.Info("ASD SMC cancel deleted PIV: asdNo={asdNo}, refNo={refNo}, pivNos={pivNos}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, referenceNo, pivNos, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new CancelDeletedPivResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                ReferenceNo = referenceNo,
                PivNos = pivNos,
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
                () => $"PIV_DETAIL piv {pivNo}: status FR -> P; PIV_REFUND: {refundRows} row(s) deleted",
                $"PIV {pivNo} has no refund request (status FR) in PIV_DETAIL. Nothing was changed.",
                (conn, tx) =>
                {
                    int detailRows = Execute(conn, tx, detailSql, P("piv_no", OracleDbType.Char, pivNo));

                    // No PIV_DETAIL row in status FR: stop before deleting anything, and RunWithAudit rolls back.
                    if (detailRows == 0)
                        return 0;

                    refundRows = Execute(conn, tx, refundSql, P("piv_no", OracleDbType.Char, pivNo));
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
            const string selectPcesthttSql = "SELECT status FROM pcesthtt WHERE estimate_no = :estimate_no FOR UPDATE";
            const string selectDashboardSql = "SELECT status FROM dashboard WHERE estimate_no = :estimate_no FOR UPDATE";
            const string pcesthttSql = "UPDATE pcesthtt SET status = :status WHERE estimate_no = :estimate_no";
            const string dashboardSql = "UPDATE dashboard SET status = :status WHERE estimate_no = :estimate_no";

            int dashboardRows = 0;
            string previousPcesthttStatus = NoRecord, previousDashboardStatus = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"PCESTHTT est {estimateNo}: status {previousPcesthttStatus} -> {status}; DASHBOARD: status {previousDashboardStatus} -> {status}",
                $"Estimate {estimateNo} was not found in PCESTHTT. Nothing was changed.",
                (conn, tx) =>
                {
                    previousPcesthttStatus = ReadPrevious(conn, tx, selectPcesthttSql, P("estimate_no", OracleDbType.Char, estimateNo))[0];
                    previousDashboardStatus = ReadPrevious(conn, tx, selectDashboardSql, P("estimate_no", OracleDbType.Char, estimateNo))[0];

                    dashboardRows = Execute(conn, tx, dashboardSql,
                        P("status", OracleDbType.Varchar2, status),
                        P("estimate_no", OracleDbType.Char, estimateNo));

                    // Zero PCESTHTT rows means the estimate does not exist: RunWithAudit rolls both updates back.
                    return Execute(conn, tx, pcesthttSql,
                        P("status", OracleDbType.Varchar2, status),
                        P("estimate_no", OracleDbType.Char, estimateNo));
                });

            logger.Info("ASD SMC estimate status change: asdNo={asdNo}, estimateNo={estimateNo}, pcesthtt={fromHtt}->{status}, dashboard={fromDash}->{status2}, dashboardRows={dash}, pcesthttRows={pce}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, estimateNo, previousPcesthttStatus, status, previousDashboardStatus, status, dashboardRows, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new EstimateStatusChangeResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                EstimateNo = estimateNo,
                PreviousPcesthttStatus = previousPcesthttStatus,
                PreviousDashboardStatus = previousDashboardStatus,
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
            const string selectPcesthmtSql = "SELECT status FROM pcesthmt WHERE project_no = :project_no FOR UPDATE";
            const string selectDashboardSql = "SELECT status FROM dashboard WHERE job_no = :project_no FOR UPDATE";
            const string pcesthmtSql = "UPDATE pcesthmt SET status = 57 WHERE project_no = :project_no";
            const string dashboardSql = "UPDATE dashboard SET status = 57 WHERE job_no = :project_no";

            int dashboardRows = 0;
            string previousPcesthmtStatus = NoRecord, previousDashboardStatus = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"PCESTHMT proj {projectNo}: status {previousPcesthmtStatus} -> 57; DASHBOARD job: status {previousDashboardStatus} -> 57",
                $"Project {projectNo} was not found in PCESTHMT. Nothing was changed.",
                (conn, tx) =>
                {
                    previousPcesthmtStatus = ReadPrevious(conn, tx, selectPcesthmtSql, P("project_no", OracleDbType.Char, projectNo))[0];
                    int pcesthmtRows = Execute(conn, tx, pcesthmtSql, P("project_no", OracleDbType.Char, projectNo));

                    // Job not in PCESTHMT: stop before touching DASHBOARD, and RunWithAudit rolls back.
                    if (pcesthmtRows == 0)
                        return 0;

                    previousDashboardStatus = ReadPrevious(conn, tx, selectDashboardSql, P("project_no", OracleDbType.Char, projectNo))[0];
                    dashboardRows = Execute(conn, tx, dashboardSql, P("project_no", OracleDbType.Char, projectNo));
                    return pcesthmtRows;
                });

            logger.Info("ASD SMC job status change: asdNo={asdNo}, projectNo={projectNo}, pcesthmt={fromHmt}->57, dashboard={fromDash}->57, pcesthmtRows={pce}, dashboardRows={dash}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, projectNo, previousPcesthmtStatus, previousDashboardStatus, audit.RowsUpdated, dashboardRows, pfNo, audit.UserId, audit.AsdFixId);

            return new JobStatusChangeResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                ProjectNo = projectNo,
                PreviousPcesthmtStatus = previousPcesthmtStatus,
                PreviousDashboardStatus = previousDashboardStatus,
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
            const string selectSql = "SELECT user_level FROM sauserm WHERE user_id = :user_id FOR UPDATE";
            const string updateSql = "UPDATE sauserm SET user_level = :user_level WHERE user_id = :user_id";

            string previousLevel = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"SAUSERM user {accountUserId}: user_level {previousLevel} -> {level}",
                $"User {accountUserId} was not found in SAUSERM. Nothing was changed.",
                (conn, tx) =>
                {
                    previousLevel = ReadPrevious(conn, tx, selectSql, P("user_id", OracleDbType.Char, accountUserId))[0];
                    return Execute(conn, tx, updateSql,
                        P("user_level", OracleDbType.Varchar2, level),
                        P("user_id", OracleDbType.Char, accountUserId));
                });

            logger.Info("ASD SMC update user level: asdNo={asdNo}, accountUserId={account}, level={from}->{level}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, accountUserId, previousLevel, level, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new UpdateUserLevelResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                AccountUserId = accountUserId,
                PreviousLevel = previousLevel,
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
            const string selectJobSql = "SELECT project_no FROM pcesthmt WHERE estimate_no = :estimate_no AND status = 22 FOR UPDATE";
            const string selectAppRefSql = "SELECT projectno FROM application_reference WHERE application_no = :estimate_no FOR UPDATE";
            const string selectPcesthttSql = "SELECT status, project_no FROM pcesthtt WHERE estimate_no = :estimate_no FOR UPDATE";
            const string pcesthmtSql = "DELETE FROM pcesthmt WHERE estimate_no = :estimate_no AND status = 22";
            const string pcestdmtSql = "DELETE FROM pcestdmt WHERE estimate_no = :estimate_no";
            const string appRefSql = "UPDATE application_reference SET projectno = NULL WHERE application_no = :estimate_no";
            const string pcesthttSql = "UPDATE pcesthtt SET status = 33, project_no = NULL WHERE estimate_no = :estimate_no";

            int pcestdmtRows = 0, appRefRows = 0, pcesthttRows = 0;
            string deletedJobNo = NoRecord, previousAppRefProjectNo = NoRecord,
                previousPcesthttStatus = NoRecord, previousPcesthttProjectNo = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"Est {estimateNo}: PCESTHMT job {deletedJobNo} deleted, PCESTDMT {pcestdmtRows} deleted; " +
                      $"APPLICATION_REFERENCE projectno {previousAppRefProjectNo} -> NULL; " +
                      $"PCESTHTT status {previousPcesthttStatus} -> 33, project_no {previousPcesthttProjectNo} -> NULL",
                $"Estimate {estimateNo} has no job in PCESTHMT with status 22. Nothing was changed.",
                (conn, tx) =>
                {
                    deletedJobNo = ReadPrevious(conn, tx, selectJobSql, P("estimate_no", OracleDbType.Char, estimateNo))[0];
                    int pcesthmtRows = Execute(conn, tx, pcesthmtSql, P("estimate_no", OracleDbType.Char, estimateNo));

                    // No status-22 job: stop before changing anything else, and RunWithAudit rolls back.
                    if (pcesthmtRows == 0)
                        return 0;

                    pcestdmtRows = Execute(conn, tx, pcestdmtSql, P("estimate_no", OracleDbType.Char, estimateNo));

                    previousAppRefProjectNo = ReadPrevious(conn, tx, selectAppRefSql, P("estimate_no", OracleDbType.Char, estimateNo))[0];
                    appRefRows = Execute(conn, tx, appRefSql, P("estimate_no", OracleDbType.Char, estimateNo));

                    string[] pcesthtt = ReadPrevious(conn, tx, selectPcesthttSql, P("estimate_no", OracleDbType.Char, estimateNo));
                    previousPcesthttStatus = pcesthtt[0];
                    previousPcesthttProjectNo = pcesthtt[1];
                    pcesthttRows = Execute(conn, tx, pcesthttSql, P("estimate_no", OracleDbType.Char, estimateNo));
                    return pcesthmtRows;
                });

            logger.Info("ASD SMC delete job no: asdNo={asdNo}, estimateNo={estimateNo}, jobNo={job}, pcesthmtDeleted={hmt}, pcestdmtDeleted={dmt}, appRefProjectNo={appRefFrom}->NULL ({appRef} rows), pcesthtt status={httStatus}->33 project_no={httProject}->NULL ({htt} rows), pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, estimateNo, deletedJobNo, audit.RowsUpdated, pcestdmtRows, previousAppRefProjectNo, appRefRows,
                previousPcesthttStatus, previousPcesthttProjectNo, pcesthttRows, pfNo, audit.UserId, audit.AsdFixId);

            return new DeleteJobNoResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                EstimateNo = estimateNo,
                DeletedJobNo = deletedJobNo,
                PreviousApplicationReferenceProjectNo = previousAppRefProjectNo,
                PreviousPcesthttStatus = previousPcesthttStatus,
                PreviousPcesthttProjectNo = previousPcesthttProjectNo,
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
            const string selectSql = "SELECT cat_cd FROM pcesthtt WHERE estimate_no = :estimate_no FOR UPDATE";
            const string updateSql = "UPDATE pcesthtt SET cat_cd = :cat_code WHERE estimate_no = :estimate_no";

            string previousCategoryCode = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"PCESTHTT est {estimateNo}: cat_cd {previousCategoryCode} -> {categoryCode}",
                $"Estimate {estimateNo} was not found in PCESTHTT. Nothing was changed.",
                (conn, tx) =>
                {
                    previousCategoryCode = ReadPrevious(conn, tx, selectSql, P("estimate_no", OracleDbType.Char, estimateNo))[0];
                    return Execute(conn, tx, updateSql,
                        P("cat_code", OracleDbType.Varchar2, categoryCode),
                        P("estimate_no", OracleDbType.Char, estimateNo));
                });

            logger.Info("ASD SMC update category code: asdNo={asdNo}, estimateNo={estimateNo}, catCode={from}->{cat}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, estimateNo, previousCategoryCode, categoryCode, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new UpdateCategoryCodeResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                EstimateNo = estimateNo,
                PreviousCategoryCode = previousCategoryCode,
                CategoryCode = categoryCode,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>
        /// ASD Error Fix - MITFIN, Update PCESTDMT: set RETURNED_QTY and RETURNED_COST to 0 for one
        /// material (RES_CD) of one estimate, and log the change in ASD_FIX, in one transaction.
        /// </summary>
        public PcestdmtReturnedZeroResult PcestdmtReturnedZero(int asdNo, string materialCode, string estimateNo, string pfNo)
        {
            const string where = " WHERE estimate_no = :estimate_no AND res_cd = :mat_cd";
            const string selectSql = "SELECT returned_qty, returned_cost FROM pcestdmt" + where + " FOR UPDATE";
            const string updateSql = "UPDATE pcestdmt SET returned_qty = 0, returned_cost = 0" + where;

            string previousQty = NoRecord, previousCost = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"PCESTDMT est {estimateNo} res_cd {materialCode}: returned_qty {previousQty} -> 0, returned_cost {previousCost} -> 0",
                $"Material {materialCode} was not found on estimate {estimateNo} in PCESTDMT. Nothing was changed.",
                (conn, tx) =>
                {
                    string[] previous = ReadPrevious(conn, tx, selectSql,
                        P("estimate_no", OracleDbType.Char, estimateNo),
                        P("mat_cd", OracleDbType.Char, materialCode));
                    previousQty = previous[0];
                    previousCost = previous[1];
                    return Execute(conn, tx, updateSql,
                        P("estimate_no", OracleDbType.Char, estimateNo),
                        P("mat_cd", OracleDbType.Char, materialCode));
                });

            logger.Info("ASD PCESTDMT returned zero: asdNo={asdNo}, estimateNo={estimateNo}, resCd={mat}, returnedQty={fromQty}->0, returnedCost={fromCost}->0, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, estimateNo, materialCode, previousQty, previousCost, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new PcestdmtReturnedZeroResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                PreviousReturnedQty = previousQty,
                PreviousReturnedCost = previousCost,
                MaterialCode = materialCode,
                EstimateNo = estimateNo,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>
        /// ASD Error Fix - MITFIN, Update INTRHMT/INPODMT Status: set STATUS to 1 in INTRHMT (by DOC_NO)
        /// and INPODMT (by BATCH_ID = the same document no.). Both updates and the ASD_FIX row are one
        /// transaction. The document must exist in INTRHMT; a missing INPODMT row is allowed.
        /// </summary>
        public IntrhmtInpodmtStatusResult IntrhmtInpodmtStatus(int asdNo, string documentNo, string pfNo)
        {
            const int newStatus = 1;
            const string selectIntrhmtSql = "SELECT status FROM intrhmt WHERE doc_no = :doc_no FOR UPDATE";
            const string selectInpodmtSql = "SELECT status FROM inpodmt WHERE batch_id = :doc_no FOR UPDATE";
            const string intrhmtSql = "UPDATE intrhmt SET status = 1 WHERE doc_no = :doc_no";
            const string inpodmtSql = "UPDATE inpodmt SET status = 1 WHERE batch_id = :doc_no";

            int inpodmtRows = 0;
            string previousIntrhmtStatus = NoRecord, previousInpodmtStatus = NoRecord;
            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                () => $"INTRHMT doc {documentNo}: status {previousIntrhmtStatus} -> 1; INPODMT batch: status {previousInpodmtStatus} -> 1",
                $"Document {documentNo} was not found in INTRHMT. Nothing was changed.",
                (conn, tx) =>
                {
                    previousIntrhmtStatus = ReadPrevious(conn, tx, selectIntrhmtSql, P("doc_no", OracleDbType.Char, documentNo))[0];
                    int intrhmtRows = Execute(conn, tx, intrhmtSql, P("doc_no", OracleDbType.Char, documentNo));

                    // Document not in INTRHMT: stop before touching INPODMT, and RunWithAudit rolls back.
                    if (intrhmtRows == 0)
                        return 0;

                    previousInpodmtStatus = ReadPrevious(conn, tx, selectInpodmtSql, P("doc_no", OracleDbType.Char, documentNo))[0];
                    inpodmtRows = Execute(conn, tx, inpodmtSql, P("doc_no", OracleDbType.Char, documentNo));
                    return intrhmtRows;
                });

            logger.Info("ASD INTRHMT/INPODMT status: asdNo={asdNo}, docNo={docNo}, intrhmt={fromHmt}->1, inpodmt={fromPod}->1, intrhmtRows={hmt}, inpodmtRows={pod}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, documentNo, previousIntrhmtStatus, previousInpodmtStatus, audit.RowsUpdated, inpodmtRows, pfNo, audit.UserId, audit.AsdFixId);

            return new IntrhmtInpodmtStatusResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                PreviousIntrhmtStatus = previousIntrhmtStatus,
                PreviousInpodmtStatus = previousInpodmtStatus,
                DocumentNo = documentNo,
                Status = newStatus,
                IntrhmtRowsUpdated = audit.RowsUpdated,
                InpodmtRowsUpdated = inpodmtRows,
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

        private static OracleParameter P(string name, OracleDbType type, object value) =>
            new OracleParameter(name, type) { Value = value ?? DBNull.Value };

        /// <summary>Runs one UPDATE/DELETE inside the fix's transaction and returns the rows it changed.</summary>
        private static int Execute(OracleConnection conn, OracleTransaction tx, string sql, params OracleParameter[] parameters)
        {
            using (var cmd = new OracleCommand(sql, conn))
            {
                cmd.BindByName = true;
                cmd.Transaction = tx;
                foreach (OracleParameter p in parameters)
                    cmd.Parameters.Add(p);
                return cmd.ExecuteNonQuery();
            }
        }

        /// <summary>Most different values listed for one column before the rest are shown as "...".</summary>
        private const int MaxPreviousValuesListed = 5;

        /// <summary>
        /// Reads the current values of the rows a fix is about to change (the SELECT ends in FOR UPDATE,
        /// so the rows stay locked until the transaction ends and the values cannot change in between).
        /// Returns one text per selected column: its value, or the different values joined with ", "
        /// when the rows disagree. NULL is shown as "Not set"; no matching row as "No record".
        /// </summary>
        private static string[] ReadPrevious(OracleConnection conn, OracleTransaction tx, string sql, params OracleParameter[] parameters)
        {
            using (var cmd = new OracleCommand(sql, conn))
            {
                cmd.BindByName = true;
                cmd.Transaction = tx;
                foreach (OracleParameter p in parameters)
                    cmd.Parameters.Add(p);

                using (OracleDataReader reader = cmd.ExecuteReader())
                {
                    var values = new List<string>[reader.FieldCount];
                    for (int i = 0; i < values.Length; i++)
                        values[i] = new List<string>();

                    while (reader.Read())
                    {
                        for (int i = 0; i < values.Length; i++)
                        {
                            string value = reader.IsDBNull(i)
                                ? NotSet
                                : Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture)?.Trim();
                            if (string.IsNullOrEmpty(value))
                                value = NotSet;
                            if (!values[i].Contains(value))
                                values[i].Add(value);
                        }
                    }

                    var result = new string[values.Length];
                    for (int i = 0; i < values.Length; i++)
                    {
                        List<string> v = values[i];
                        if (v.Count == 0)
                            result[i] = NoRecord;
                        else if (v.Count <= MaxPreviousValuesListed)
                            result[i] = string.Join(", ", v);
                        else
                            result[i] = string.Join(", ", v.GetRange(0, MaxPreviousValuesListed)) + ", ...";
                    }
                    return result;
                }
            }
        }

        /// <summary>Size of ASD_FIX.MESSAGE (VARCHAR2(150)). Change this if the column is resized.</summary>
        internal const int AuditMessageMaxBytes = 150;

        /// <summary>
        /// Shortens a trace message to fit ASD_FIX.MESSAGE, ending with "..." when it was cut.
        /// Counts UTF-8 bytes, so it also fits a byte-sized column when the text is not plain ASCII.
        /// </summary>
        internal static string FitAuditMessage(string message)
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
        /// Runs one ASD fix in a transaction: looks up the user's role, runs the fix (which reads the
        /// values it replaces and returns the rows it changed), and records the change in ASD_FIX.
        /// Zero rows changed, or any error, rolls everything back.
        /// <paramref name="buildMessage"/> is called after the fix has run, so it can describe the
        /// previous and new values; its text is stored in ASD_FIX.MESSAGE, shortened to fit if needed.
        /// </summary>
        private AsdFixAudit RunWithAudit(int asdNo, string pfNo, Func<string> buildMessage, string notFoundMessage,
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
                            cmd.Parameters.Add("message", OracleDbType.Varchar2).Value = FitAuditMessage(buildMessage());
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
