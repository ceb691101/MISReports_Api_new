using System.Configuration;
using MISReports_Api.Models;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;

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
        public InwrhmtmStatusResult ChangeInwrhmtmStatus(int asdNo, int changeStatus, int currentStatus,
            string materialCode, string costCenter, string warehouse, string gradeCode, string pfNo)
        {
            const string sql = @"
UPDATE INWRHMTM SET status = :change_status
 WHERE mat_cd = :mat_code
   AND dept_id = :costcenter
   AND wrh_cd = :ware_house
   AND status = :current_status
   AND grade_cd = :grade_cd";

            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"No INWRHMTM record has material {materialCode}, cost center {costCenter}, warehouse {warehouse}, grade {gradeCode} and status {currentStatus}. Nothing was changed.",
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
                        cmd.Parameters.Add("current_status", OracleDbType.Int32).Value = currentStatus;
                        cmd.Parameters.Add("grade_cd", OracleDbType.Char).Value = gradeCode;
                        return cmd.ExecuteNonQuery();
                    }
                });

            logger.Info("ASD INWRHMTM status change: asdNo={asdNo}, mat={mat}, dept={dept}, wrh={wrh}, grade={grade}, {from}->{to}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, materialCode, costCenter, warehouse, gradeCode, currentStatus, changeStatus, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new InwrhmtmStatusResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                MaterialCode = materialCode,
                CostCenter = costCenter,
                Warehouse = warehouse,
                GradeCode = gradeCode,
                CurrentStatus = currentStatus,
                ChangeStatus = changeStatus,
                RowsUpdated = audit.RowsUpdated,
                PfNo = pfNo,
                UserId = audit.UserId,
            };
        }

        /// <summary>Change FIFO warehouse code: set INISSDMT.WRH_CD for one document of a cost center.</summary>
        public FifoWarehouseResult ChangeFifoWarehouse(int asdNo, string costCenter, string warehouse, string documentNo, string pfNo)
        {
            const string sql = "UPDATE INISSDMT SET wrh_cd = :warehouse WHERE dept_id = :costcenter AND doc_no = :document_no";

            AsdFixAudit audit = RunWithAudit(asdNo, pfNo,
                $"Document {documentNo} was not found in INISSDMT for cost center {costCenter}. Nothing was changed.",
                (conn, tx) =>
                {
                    using (var cmd = new OracleCommand(sql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.Transaction = tx;
                        cmd.Parameters.Add("warehouse", OracleDbType.Char).Value = warehouse;
                        cmd.Parameters.Add("costcenter", OracleDbType.Char).Value = costCenter;
                        cmd.Parameters.Add("document_no", OracleDbType.Char).Value = documentNo;
                        return cmd.ExecuteNonQuery();
                    }
                });

            logger.Info("ASD FIFO warehouse change: asdNo={asdNo}, dept={dept}, docNo={docNo}, wrh={wrh}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                asdNo, costCenter, documentNo, warehouse, audit.RowsUpdated, pfNo, audit.UserId, audit.AsdFixId);

            return new FifoWarehouseResult
            {
                AsdFixId = audit.AsdFixId,
                AsdNo = asdNo,
                CostCenter = costCenter,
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

        private class AsdFixAudit
        {
            public int AsdFixId;
            public string UserId;
            public int RowsUpdated;
        }

        /// <summary>
        /// Runs one ASD fix in a transaction: looks up the user's role, runs the update
        /// (which returns the rows it changed), and records the change in ASD_FIX.
        /// Zero rows changed, or any error, rolls everything back.
        /// </summary>
        private AsdFixAudit RunWithAudit(int asdNo, string pfNo, string notFoundMessage,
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
                        using (var cmd = new OracleCommand("SELECT NVL(MAX(asd_fix_id), 0) + 1 FROM asd_fix", conn))
                        {
                            cmd.Transaction = tx;
                            asdFixId = Convert.ToInt32(cmd.ExecuteScalar());
                        }

                        using (var cmd = new OracleCommand(@"
INSERT INTO asd_fix (asd_fix_id, asd_no, pfno, user_id, add_date)
VALUES (:asd_fix_id, :asd_no, :pfno, :user_id, SYSDATE)", conn))
                        {
                            cmd.BindByName = true;
                            cmd.Transaction = tx;
                            cmd.Parameters.Add("asd_fix_id", OracleDbType.Int32).Value = asdFixId;
                            cmd.Parameters.Add("asd_no", OracleDbType.Int32).Value = asdNo;
                            cmd.Parameters.Add("pfno", OracleDbType.Char).Value = pfNo;
                            cmd.Parameters.Add("user_id", OracleDbType.Char).Value = roleId;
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
