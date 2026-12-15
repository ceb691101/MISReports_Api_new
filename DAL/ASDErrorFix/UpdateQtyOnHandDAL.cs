using System.Configuration;
using MISReports_Api.Models;
using Oracle.ManagedDataAccess.Client;
using System;

namespace MISReports_Api.DAL
{
    /// <summary>Thrown for a request that cannot be applied (no matching row, several rows, no role, ...).</summary>
    public class UpdateQtyOnHandException : Exception
    {
        public UpdateQtyOnHandException(string message) : base(message) { }
    }

    /// <summary>
    /// ASD Error Fix - Update Quantity on Hand in INWRHMTM: sets QTY_ON_HAND = 1 and
    /// QTY_ALOCATD = 0 on exactly one INWRHMTM row and records the change in ASD_FIX,
    /// both in one Oracle transaction.
    /// </summary>
    public class UpdateQtyOnHandDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private const string UpdateSql = @"
UPDATE INWRHMTM
   SET QTY_ON_HAND = 1,
       QTY_ALOCATD = 0
 WHERE MAT_CD   = :mat_cd
   AND DEPT_ID  = :dept_id
   AND GRADE_CD = :grade_cd
   AND WRH_CD   = :wrh_cd";

        // Reads the values the update is about to overwrite. FOR UPDATE locks the matching
        // row(s) until commit/rollback, so the values shown to the user are the ones replaced.
        private const string SelectOriginalSql = @"
SELECT QTY_ON_HAND, QTY_ALOCATD
  FROM INWRHMTM
 WHERE MAT_CD   = :mat_cd
   AND DEPT_ID  = :dept_id
   AND GRADE_CD = :grade_cd
   AND WRH_CD   = :wrh_cd
   FOR UPDATE";

        private readonly string _connectionString;

        public UpdateQtyOnHandDAL()
        {
            ConnectionStringSettings settings = ConfigurationManager.ConnectionStrings["HQOracle"];
            if (settings == null || string.IsNullOrWhiteSpace(settings.ConnectionString))
                throw new ConfigurationErrorsException("The 'HQOracle' connection string is missing or empty.");
            _connectionString = settings.ConnectionString;
        }

        public UpdateQtyOnHandResult UpdateQuantityOnHand(
            int asdNo, string materialCode, string deptId, string gradeCode, string warehouseCode, string pfNo)
        {
            using (var conn = new OracleConnection(_connectionString))
            {
                conn.Open();
                using (OracleTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        // USER_ID is the user's MIS role, looked up here rather than taken from the request
                        // (same convention as StatusChangeDAL).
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
                            throw new UpdateQtyOnHandException($"No MIS role is assigned to EPF {pfNo}. Nothing was changed.");
                        if (roleId.Length > 10)
                            roleId = roleId.Substring(0, 10); // ASD_FIX.USER_ID is CHAR(10)

                        // Remember the current quantities before they are overwritten.
                        decimal? previousQtyOnHand = null;
                        decimal? previousQtyAllocated = null;
                        int matchingRows = 0;
                        using (var cmd = new OracleCommand(SelectOriginalSql, conn))
                        {
                            cmd.BindByName = true;
                            cmd.Transaction = tx;
                            cmd.Parameters.Add("mat_cd", OracleDbType.Char).Value = materialCode;
                            cmd.Parameters.Add("dept_id", OracleDbType.Char).Value = deptId;
                            cmd.Parameters.Add("grade_cd", OracleDbType.Char).Value = gradeCode;
                            cmd.Parameters.Add("wrh_cd", OracleDbType.Char).Value = warehouseCode;
                            using (OracleDataReader reader = cmd.ExecuteReader())
                            {
                                while (reader.Read())
                                {
                                    matchingRows++;
                                    if (matchingRows == 1)
                                    {
                                        previousQtyOnHand = reader.IsDBNull(0) ? (decimal?)null : Convert.ToDecimal(reader.GetValue(0));
                                        previousQtyAllocated = reader.IsDBNull(1) ? (decimal?)null : Convert.ToDecimal(reader.GetValue(1));
                                    }
                                }
                            }
                        }

                        int rowsUpdated;
                        using (var cmd = new OracleCommand(UpdateSql, conn))
                        {
                            cmd.BindByName = true;
                            cmd.Transaction = tx;
                            // CHAR binds compare with blank-padding, so values match whether the
                            // INWRHMTM columns are CHAR or VARCHAR2 (as in StatusChangeDAL for doc_no).
                            cmd.Parameters.Add("mat_cd", OracleDbType.Char).Value = materialCode;
                            cmd.Parameters.Add("dept_id", OracleDbType.Char).Value = deptId;
                            cmd.Parameters.Add("grade_cd", OracleDbType.Char).Value = gradeCode;
                            cmd.Parameters.Add("wrh_cd", OracleDbType.Char).Value = warehouseCode;
                            rowsUpdated = cmd.ExecuteNonQuery();
                        }

                        if (rowsUpdated == 0)
                            throw new UpdateQtyOnHandException(
                                $"No INWRHMTM record found for material {materialCode}, CSC No. {deptId}, grade {gradeCode}, warehouse {warehouseCode}. Nothing was changed.");
                        if (rowsUpdated > 1)
                            throw new UpdateQtyOnHandException(
                                $"{rowsUpdated} INWRHMTM records match these values. Exactly one record can be updated, so nothing was changed.");

                        // Trace saved in ASD_FIX.MESSAGE: the table, the row, and each value before -> after.
                        string message =
                            $"INWRHMTM mat {materialCode} csc {deptId} grade {gradeCode} wh {warehouseCode}: " +
                            $"qty_on_hand {FormatQty(previousQtyOnHand)} -> 1, qty_alocatd {FormatQty(previousQtyAllocated)} -> 0";

                        int asdFixId;
                        using (var cmd = new OracleCommand("SELECT ASD_FIX_ID_SEQ.NEXTVAL FROM DUAL", conn))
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
                            cmd.Parameters.Add("message", OracleDbType.Varchar2).Value = StatusChangeDAL.FitAuditMessage(message);
                            cmd.ExecuteNonQuery();
                        }

                        // Both statements succeeded: commit them together.
                        tx.Commit();

                        logger.Info("ASD qty-on-hand update: asdNo={asdNo}, mat={mat}, dept={dept}, grade={grade}, wrh={wrh}, qtyOnHand={fromQoh}->1, qtyAllocated={fromAlloc}->0, pfNo={pfNo}, role={role}, asdFixId={id}",
                            asdNo, materialCode, deptId, gradeCode, warehouseCode, FormatQty(previousQtyOnHand), FormatQty(previousQtyAllocated), pfNo, roleId, asdFixId);

                        return new UpdateQtyOnHandResult
                        {
                            AsdFixId = asdFixId,
                            AsdNo = asdNo,
                            MaterialCode = materialCode,
                            DeptId = deptId,
                            GradeCode = gradeCode,
                            WarehouseCode = warehouseCode,
                            PreviousQtyOnHand = previousQtyOnHand,
                            PreviousQtyAllocated = previousQtyAllocated,
                            QtyOnHand = 1,
                            QtyAllocated = 0,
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

        /// <summary>A quantity for the ASD_FIX trace: NULL is written as "Not set", like on the screen.</summary>
        private static string FormatQty(decimal? value) =>
            value.HasValue ? value.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : StatusChangeDAL.NotSet;
    }
}
