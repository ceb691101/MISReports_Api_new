using MISReports_Api.Models.ConstructionNew;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Threading.Tasks;

namespace MISReports_Api.DAL.ConstructionNew
{
    public class ProgressJobsAllDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        private const string Sql = @"
            SELECT DISTINCT
                   c.sestimate_no AS Plan_no,
                   (SELECT MAX(total_cost) FROM spstdesthmt WHERE std_no = c.sestimate_no) AS commercial_cost,
                   A.file_no,
                   D.project_no,
                   TRIM(A.fund_id) AS fund_id,
                   A.decrp,
                   c.file_ref,
                   A.HT_33,
                   A.sub_33,
                   A.Aug_sub,
                   A.LT3_Phase,
                   A.LTS_Phase,
                   A.LT1_3,
                   A.LT2_3,
                   A.combine_run,
                   A.ABC5W,
                   A.ABC4W,
                   A.ABCSECCT,
                   A.NO_POLE_TOBE_SHIFT AS HT_Poles_To_be_Shifted,
                   A.NO_POLE_SHIFTED AS LT_Poles_To_be_Shifted,
                   A.NO_HT_POLE AS HT_Poles_Shifted,
                   A.NO_LT_POLE AS LT_Poles_Shifted,
                   A.gang_days_required,
                   A.con_by,
                   A.sup_by,
                   B.cpercentage AS cpercentage,
                   '' AS remarks,
                   D.std_cost AS std_cost,
                   (SELECT MAX(dept_nm) FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS CCT_NAME
              FROM pcmilesumary B,
                   pcinitialdata A,
                   estimate_referencebs C,
                   pcesthmt D
             WHERE A.dept_id = B.dept_id
               AND TRIM(A.file_no) = TRIM(B.project_no)
               AND TRIM(A.file_no) = C.westimate_no
               AND A.dept_id = C.dept_id
               AND TRIM(A.dept_id) = TRIM(:costctr)
               AND B.cpercentage >= :fromNo
               AND B.cpercentage <= :toNo
               AND D.status != 3
               AND TRIM(D.estimate_no) = TRIM(C.westimate_no)
               AND D.dept_id = C.dept_id
             GROUP BY TRIM(A.fund_id),
                      A.con_by,
                      A.file_no,
                      D.project_no,
                      A.sup_by,
                      A.decrp,
                      B.cpercentage,
                      b.project_no,
                      c.file_ref,
                      b.mile_id,
                      C.westimate_no,
                      C.dept_id,
                      D.std_cost,
                      A.HT_33,
                      A.sub_33,
                      A.Aug_sub,
                      A.LT3_Phase,
                      A.LTS_Phase,
                      A.LT1_3,
                      A.LT2_3,
                      A.combine_run,
                      A.ABC5W,
                      A.ABC4W,
                      A.ABCSECCT,
                      A.NO_POLE_TOBE_SHIFT,
                      A.NO_POLE_SHIFTED,
                      A.NO_HT_POLE,
                      A.NO_LT_POLE,
                      A.gang_days_required,
                      c.sestimate_no
            UNION ALL
            SELECT DISTINCT
                   c.sestimate_no AS Plan_no,
                   (SELECT MAX(total_cost) FROM spstdesthmt WHERE std_no = c.sestimate_no) AS commercial_cost,
                   A.file_no,
                   A.project_no,
                   TRIM(A.fund_id) AS fund_id,
                   A.decrp,
                   c.file_ref,
                   A.HT_33,
                   A.sub_33,
                   A.Aug_sub,
                   A.LT3_Phase,
                   A.LTS_Phase,
                   A.LT1_3,
                   A.LT2_3,
                   A.combine_run,
                   A.ABC5W,
                   A.ABC4W,
                   A.ABCSECCT,
                   A.NO_POLE_TOBE_SHIFT AS HT_Poles_To_be_Shifted,
                   A.NO_POLE_SHIFTED AS LT_Poles_To_be_Shifted,
                   A.NO_HT_POLE AS HT_Poles_Shifted,
                   A.NO_LT_POLE AS LT_Poles_Shifted,
                   A.gang_days_required,
                   A.con_by,
                   A.sup_by,
                   B.cpercentage AS cpercentage,
                   '' AS remarks,
                   D.std_cost AS std_cost,
                   (SELECT MAX(dept_nm) FROM gldeptm WHERE TRIM(dept_id) = TRIM(:costctr)) AS CCT_NAME
              FROM pcmilesumary B,
                   pcinitialdata A,
                   estimate_referencebs C,
                   pcesthtt D
             WHERE A.dept_id = B.dept_id
               AND TRIM(A.file_no) = TRIM(B.project_no)
               AND TRIM(A.file_no) = C.westimate_no
               AND A.dept_id = C.dept_id
               AND TRIM(A.dept_id) = TRIM(:costctr)
               AND B.cpercentage >= :fromNo
               AND B.cpercentage <= :toNo
               AND TRIM(D.estimate_no) = TRIM(C.westimate_no)
               AND D.dept_id = C.dept_id
               AND NOT EXISTS (
                     SELECT 1
                       FROM pcesthmt h
                      WHERE TRIM(h.estimate_no) = TRIM(D.estimate_no)
                        AND h.dept_id = D.dept_id
               )
             GROUP BY TRIM(A.fund_id),
                      A.con_by,
                      A.file_no,
                      A.project_no,
                      A.sup_by,
                      A.decrp,
                      B.cpercentage,
                      b.project_no,
                      c.file_ref,
                      b.mile_id,
                      C.westimate_no,
                      C.dept_id,
                      D.std_cost,
                      A.HT_33,
                      A.sub_33,
                      A.Aug_sub,
                      A.LT3_Phase,
                      A.LTS_Phase,
                      A.LT1_3,
                      A.LT2_3,
                      A.combine_run,
                      A.ABC5W,
                      A.ABC4W,
                      A.ABCSECCT,
                      A.NO_POLE_TOBE_SHIFT,
                      A.NO_POLE_SHIFTED,
                      A.NO_HT_POLE,
                      A.NO_LT_POLE,
                      A.gang_days_required,
                      c.sestimate_no
             ORDER BY fund_id, project_no, Plan_no, file_no";

        public async Task<List<ProgressJobsAllModel>> GetProgressJobsAll(
            string costctr,
            decimal fromNo,
            decimal toNo)
        {
            if (string.IsNullOrWhiteSpace(costctr))
                throw new ArgumentException("Cost center is required.", nameof(costctr));

            if (toNo < fromNo)
                throw new ArgumentException("To No cannot be less than From No.", nameof(toNo));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            string trimmedCostCtr = costctr.Trim();
            var list = new List<ProgressJobsAllModel>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(Sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.CommandTimeout = 180;
                    cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = trimmedCostCtr });
                    cmd.Parameters.Add(new OracleParameter("fromNo", OracleDbType.Decimal) { Value = fromNo });
                    cmd.Parameters.Add(new OracleParameter("toNo", OracleDbType.Decimal) { Value = toNo });

                    await conn.OpenAsync();
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            list.Add(new ProgressJobsAllModel
                            {
                                PlanNo = SafeGetString(reader, "Plan_no"),
                                CommercialCost = SafeGetDecimal(reader, "commercial_cost"),
                                FileNo = SafeGetString(reader, "file_no"),
                                ProjectNo = SafeGetString(reader, "project_no"),
                                FundId = SafeGetString(reader, "fund_id"),
                                Decrp = SafeGetString(reader, "decrp"),
                                FileRef = SafeGetString(reader, "file_ref"),
                                Ht33 = SafeGetDecimal(reader, "HT_33"),
                                Sub33 = SafeGetDecimal(reader, "sub_33"),
                                AugSub = SafeGetDecimal(reader, "Aug_sub"),
                                Lt3Phase = SafeGetDecimal(reader, "LT3_Phase"),
                                LtsPhase = SafeGetDecimal(reader, "LTS_Phase"),
                                Lt13 = SafeGetDecimal(reader, "LT1_3"),
                                Lt23 = SafeGetDecimal(reader, "LT2_3"),
                                CombineRun = SafeGetDecimal(reader, "combine_run"),
                                Abc5W = SafeGetDecimal(reader, "ABC5W"),
                                Abc4W = SafeGetDecimal(reader, "ABC4W"),
                                AbcSecct = SafeGetDecimal(reader, "ABCSECCT"),
                                HtPolesToBeShifted = SafeGetDecimal(reader, "HT_Poles_To_be_Shifted"),
                                LtPolesToBeShifted = SafeGetDecimal(reader, "LT_Poles_To_be_Shifted"),
                                HtPolesShifted = SafeGetDecimal(reader, "HT_Poles_Shifted"),
                                LtPolesShifted = SafeGetDecimal(reader, "LT_Poles_Shifted"),
                                GangDaysRequired = SafeGetDecimal(reader, "gang_days_required"),
                                ConBy = SafeGetString(reader, "con_by"),
                                SupBy = SafeGetString(reader, "sup_by"),
                                CPercentage = SafeGetDecimal(reader, "cpercentage"),
                                Remarks = SafeGetString(reader, "remarks"),
                                StdCost = SafeGetDecimal(reader, "std_cost"),
                                CctName = SafeGetString(reader, "CCT_NAME")
                            });
                        }
                    }
                }

                return list;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetProgressJobsAll failed for costctr={costctr}, fromNo={fromNo}, toNo={toNo}", costctr, fromNo, toNo);
                throw new Exception($"Database operation failed: {ex.Message}", ex);
            }
        }

        private static string SafeGetString(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;

            return reader.GetValue(ordinal)?.ToString()?.Trim();
        }

        private static decimal? SafeGetDecimal(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;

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
