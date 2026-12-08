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
    /// ASD Error Fix - Status Change: sets STATUS on one document and records the
    /// change in ASD_FIX, both in one transaction.
    /// </summary>
    public class StatusChangeDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        /// <summary>
        /// The only tables this screen may update. A table name cannot be a bind
        /// variable, so the SQL is chosen from this fixed list and never built from
        /// the request text.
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

        public StatusChangeResult ChangeStatus(int asdNo, string tableName, string documentNo, int status, string pfNo)
        {
            string table = tableName.Trim().ToUpperInvariant();
            string updateSql = UpdateSqlByTable[table];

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

                        int rowsUpdated;
                        using (var cmd = new OracleCommand(updateSql, conn))
                        {
                            cmd.BindByName = true;
                            cmd.Transaction = tx;
                            cmd.Parameters.Add("status", OracleDbType.Int32).Value = status;
                            // doc_no is a blank-padded CHAR column: a CHAR bind compares with padding
                            // (like a literal in SQL Developer); a VARCHAR2 bind would match nothing.
                            cmd.Parameters.Add("document_no", OracleDbType.Char).Value = documentNo;
                            rowsUpdated = cmd.ExecuteNonQuery();
                        }
                        if (rowsUpdated == 0)
                            throw new StatusChangeException($"Document {documentNo} was not found in {table}. Nothing was changed.");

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

                        logger.Info("ASD status change: asdNo={asdNo}, table={table}, docNo={docNo}, status={status}, rows={rows}, pfNo={pfNo}, role={role}, asdFixId={id}",
                            asdNo, table, documentNo, status, rowsUpdated, pfNo, roleId, asdFixId);

                        return new StatusChangeResult
                        {
                            AsdFixId = asdFixId,
                            AsdNo = asdNo,
                            TableName = table,
                            DocumentNo = documentNo,
                            Status = status,
                            RowsUpdated = rowsUpdated,
                            PfNo = pfNo,
                            UserId = roleId,
                        };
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
