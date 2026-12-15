using MISReports_Api.Models.Commercial;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Globalization;
using System.Threading.Tasks;

namespace MISReports_Api.DAL.Commercial
{
    public class SPSStatusReportDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;

        private const string StatusCaseExpr = @"
            (case when b.status = 1  then 'New'
                  when b.status = 2  then 'Modified'
                  when b.status = 5  then 'Rejected'
                  when b.status = 10 then 'To be validate by Electrical Engineer'
                  when b.status = 12 then 'Validated by Electrical Engineer'
                  when b.status = 20 then 'To be validate by Planning Engineer'
                  when b.status = 21 then 'Validated by Planning Engineer'
                  when b.status = 30 then 'To be validate by Chief Engineer'
                  when b.status = 32 then 'Approved by Chief Engineer/To be Approved by DGM'
                  when b.status = 40 then 'To be Approved by DGM'
                  when b.status = 42 then 'Approved by DGM'
                  when b.status = 50 then 'Approved Estimates'
                  when b.status = 56 then 'To be confirmed By DEO'
                  when b.status = 55 then 'To be confirmed By ACCT_REV'
                  when b.status = 60 then 'PIV II Confirmed'
                  when b.status = 61 then 'PIV II For Security Deposit'
                  when b.status = 70 then 'Sent for Construction/Maintenance'
                  when b.status = 80 then 'Work Estimate Job Allocated'
                  else NULL end)";

        private const string Sql = @"
            select b1.application_no,
                   a.street_address,
                   a.suburb,
                   a.city,
                   (a.first_name || '  ' || a.last_name) as fullname,
                   b.description,
                   b.entry_by as ent_by,
                   TO_CHAR(b.entry_date, 'yyyy/mm/dd') as entry_date,
                   b.PLANING_BY,
                   TO_CHAR(b.PLANING_date, 'yyyy/mm/dd') as PLANING_date,
                   b.VALIDATE_BY_CE as VALIDATE_BY,
                   TO_CHAR(b.VALIDATE_date_CE, 'yyyy/mm/dd') as VALIDATE_date,
                   " + StatusCaseExpr + @" as tran_status,
                   b.POST_DEPTID,
                   (select dept_nm from gldeptm where trim(dept_id) = :costctr) as CCT_NAME
              from applications b1,
                   applicant a,
                   SPSTDESTHMT b
             where b.app_no = b1.application_no
               and b.dept_id = b1.dept_id
               and b1.id_no = a.id_no
               and trim(a.dept_id) = trim(b1.dept_id)
               and trim(a.dept_id) = :costctr
               and b.entry_date >= TO_DATE(:fromDate, 'yyyy/mm/dd')
               and b.entry_date <= TO_DATE(:toDate, 'yyyy/mm/dd')
             group by " + StatusCaseExpr + @",
                      a.first_name,
                      a.last_name,
                      b1.application_no,
                      a.street_address,
                      a.suburb,
                      a.city,
                      b.description,
                      b.status,
                      b.entry_by,
                      b.entry_date,
                      b.PLANING_BY,
                      b.PLANING_date,
                      b.POST_DEPTID,
                      b.VALIDATE_BY_CE,
                      b.VALIDATE_date_CE
             order by " + StatusCaseExpr + @", 1";

        public async Task<List<SPSStatusReportModel>> GetSPSStatusReport(
            string costctr,
            DateTime fromDate,
            DateTime toDate)
        {
            if (string.IsNullOrWhiteSpace(costctr))
                throw new ArgumentException("Cost center is required.", nameof(costctr));

            if (toDate.Date < fromDate.Date)
                throw new ArgumentException("To date cannot be earlier than from date.", nameof(toDate));

            if (string.IsNullOrWhiteSpace(_connectionString))
                throw new InvalidOperationException("HQOracle connection string is missing.");

            string trimmedCostCtr = costctr.Trim();
            string formattedFromDate = fromDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            string formattedToDate = toDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            var list = new List<SPSStatusReportModel>();

            try
            {
                using (var conn = new OracleConnection(_connectionString))
                using (var cmd = new OracleCommand(Sql, conn))
                {
                    cmd.CommandType = CommandType.Text;
                    cmd.BindByName = true;
                    cmd.CommandTimeout = 180;
                    cmd.Parameters.Add(new OracleParameter("costctr", OracleDbType.Varchar2) { Value = trimmedCostCtr });
                    cmd.Parameters.Add(new OracleParameter("fromDate", OracleDbType.Varchar2) { Value = formattedFromDate });
                    cmd.Parameters.Add(new OracleParameter("toDate", OracleDbType.Varchar2) { Value = formattedToDate });

                    await conn.OpenAsync();

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            list.Add(new SPSStatusReportModel
                            {
                                ApplicationNo = SafeGetString(reader, "application_no"),
                                StreetAddress = SafeGetString(reader, "street_address"),
                                Suburb = SafeGetString(reader, "suburb"),
                                City = SafeGetString(reader, "city"),
                                FullName = SafeGetString(reader, "fullname"),
                                Description = SafeGetString(reader, "description"),
                                EntBy = SafeGetString(reader, "ent_by"),
                                EntryDate = SafeGetString(reader, "entry_date"),
                                PlanningBy = SafeGetString(reader, "PLANING_BY"),
                                PlanningDate = SafeGetString(reader, "PLANING_date"),
                                ValidateBy = SafeGetString(reader, "VALIDATE_BY"),
                                ValidateDate = SafeGetString(reader, "VALIDATE_date"),
                                TranStatus = SafeGetString(reader, "tran_status"),
                                PostDeptId = SafeGetString(reader, "POST_DEPTID"),
                                CctName = SafeGetString(reader, "CCT_NAME")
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
                    "GetSPSStatusReport failed. costctr={costctr}, fromDate={fromDate}, toDate={toDate}",
                    trimmedCostCtr,
                    formattedFromDate,
                    formattedToDate);
                throw new Exception($"Database operation failed: {ex.Message}", ex);
            }
        }

        private static string SafeGetString(OracleDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            return reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal)?.ToString()?.Trim();
        }
    }
}
