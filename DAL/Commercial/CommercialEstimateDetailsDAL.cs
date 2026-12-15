using System.Configuration;
using MISReports_Api.Models;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace MISReports_Api.DAL
{
    // Commercial Estimate Details
    // Part 1: estimates with a PIV - Part 2: estimates without a PIV
    public class CommercialEstimateDetailsDAL
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        // Columns shared by both parts of the union
        private const string CommonColumns = @"
                   ap.id_no,
                   (ap.first_name || '  ' || ap.last_name) as name,
                   (ap.street_address || '  ' || ap.suburb || '  ' || ap.city) as address,
                   a.scheme_name as scheme,
                   a.district,
                   a.electorate,
                   a.aga_division,
                   a.gs_division,
                   a.servicedeponame,
                   a.fund_source,
                   d.application_no,
                   (select allocated_to from spestedy where reference_no = b.app_no) as allocated_to,
                   (select (case when status = 'E' then 'Estimate created'
                                 when status = 'A' then 'Estimate not created'
                                 when status = 'S' then 'Service Estimate created'
                                 else 'UNKNOWN - Status ' || status end)
                      from spestedy where reference_no = b.app_no) as estimate_created,
                   b.description,
                   b.toconpay,
                   (case when b.status = 1  then 'New Estimate'
                         when b.status = 2  then 'Modified Estimate'
                         when b.status = 5  then 'Rejected'
                         when b.status = 8  then 'To be validate by Electrical Superintendent'
                         when b.status = 10 then 'To be validate by Electrical Engineer'
                         when b.status = 20 then 'To be validate by Planning Engineer'
                         when b.status = 30 then 'To be validate by Chief Engineer'
                         when b.status = 35 then 'To be validate by Planning Chief Engineer'
                         when b.status = 40 then 'To be Approved by DGM'
                         when b.status = 50 then 'Approved Estimates'
                         when b.status = 55 then 'To be confirmed By ACCT_REV'
                         when b.status = 56 then 'To be confirmed By DEO'
                         when b.status = 60 then 'PIV II Confirmed'
                         when b.status = 70 then 'Sent for Construction/Maintenance'
                         when b.status = 80 then 'Work Estimate Job Allocated By Construction'
                         else 'UNKNOWN - status ' || b.status end) as app_status,
                   b.approved_date,
                   (case when b.status = 80 then 'Yes' else 'No' end) as all_const,
                   b.contingency,
                   (select a1.demand from wiring_land_detail a1
                     where a1.application_id = a.application_id and a1.dept_id = a.dept_id) as demand,";

        private const string CommonFrom = @"
              from applications aplia, applicant ap, wiring_land_detail_con a, application_reference d, spstdesthmt b";

        private const string CommonWhere = @"
               and aplia.id_no = ap.id_no
               and aplia.application_id = d.application_id
               and aplia.application_id = a.application_id
               and a.application_id = d.application_id
               and d.application_no = b.std_no
               and a.dept_id = b.dept_id
               and b.dept_id = :costctr
               and b.entry_date >= :fromDate
               and b.entry_date <= :toDate";

        private static readonly string Sql = @"
            select distinct" + CommonColumns + @"
                   p.piv_no,
                   p.piv_amount,
                   p.piv_date,
                   p.cheque_no,
                   p.paid_date,
                   (select dept_nm from gldeptm where dept_id = :costctr) as cct_name" + CommonFrom + @",
                   piv_detail p
             where p.reference_no = d.application_no
               and p.reference_type = 'EST'" + CommonWhere + @"

            union all

            select distinct" + CommonColumns + @"
                   null as piv_no,
                   null as piv_amount,
                   null as piv_date,
                   null as cheque_no,
                   null as paid_date,
                   (select dept_nm from gldeptm where dept_id = :costctr) as cct_name" + CommonFrom + @"
             where not exists (select 1 from piv_detail p
                                where p.reference_no = d.application_no
                                  and p.dept_id = :costctr
                                  and p.reference_type = 'EST')" + CommonWhere + @"
             order by 9";

        public async Task<List<CommercialEstimateDetailsModel>> GetEstimateDetails(
            string costctr, DateTime fromDate, DateTime toDate)
        {
            var list = new List<CommercialEstimateDetailsModel>();
            costctr = costctr?.Trim();

            Debug.WriteLine($"GetEstimateDetails started: costctr={costctr}, from={fromDate:yyyy/MM/dd}, to={toDate:yyyy/MM/dd}");

            try
            {
                string connectionString = ConfigurationManager.ConnectionStrings["HQOracle"]?.ConnectionString;
                if (string.IsNullOrEmpty(connectionString))
                    throw new Exception("Connection string HQOracle is null or empty");

                using (var conn = new OracleConnection(connectionString))
                {
                    await conn.OpenAsync();

                    using (var cmd = new OracleCommand(Sql, conn))
                    {
                        cmd.BindByName = true;
                        cmd.CommandTimeout = 180; // 3 minutes timeout
                        cmd.Parameters.Add("costctr", OracleDbType.Varchar2).Value = costctr;
                        cmd.Parameters.Add("fromDate", OracleDbType.Date).Value = fromDate.Date;
                        cmd.Parameters.Add("toDate", OracleDbType.Date).Value = toDate.Date;

                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            while (await reader.ReadAsync())
                            {
                                list.Add(new CommercialEstimateDetailsModel
                                {
                                    IdNo = SafeGetString(reader, "id_no")?.Trim(),
                                    Name = SafeGetString(reader, "name")?.Trim(),
                                    Address = SafeGetString(reader, "address")?.Trim(),
                                    SchemeName = SafeGetString(reader, "scheme")?.Trim(),
                                    District = SafeGetString(reader, "district")?.Trim(),
                                    Electorate = SafeGetString(reader, "electorate")?.Trim(),
                                    AgaDivision = SafeGetString(reader, "aga_division")?.Trim(),
                                    GsDivision = SafeGetString(reader, "gs_division")?.Trim(),
                                    ServiceDepotName = SafeGetString(reader, "servicedeponame")?.Trim(),
                                    FundSource = SafeGetString(reader, "fund_source")?.Trim(),
                                    ApplicationNo = SafeGetString(reader, "application_no")?.Trim(),
                                    AllocatedTo = SafeGetString(reader, "allocated_to")?.Trim(),
                                    EstimateCreated = SafeGetString(reader, "estimate_created")?.Trim(),
                                    Description = SafeGetString(reader, "description")?.Trim(),
                                    EstimateCost = SafeGetDecimal(reader, "toconpay"),
                                    ApplicationStatus = SafeGetString(reader, "app_status")?.Trim(),
                                    ApprovedDate = SafeGetDateTime(reader, "approved_date"),
                                    AllocatedForConstruction = SafeGetString(reader, "all_const"),
                                    Contingency = SafeGetDecimal(reader, "contingency"),
                                    Demand = SafeGetString(reader, "demand")?.Trim(),
                                    PivNo = SafeGetString(reader, "piv_no")?.Trim(),
                                    PivAmount = SafeGetDecimal(reader, "piv_amount"),
                                    PivDate = SafeGetDateTime(reader, "piv_date"),
                                    ChequeNo = SafeGetString(reader, "cheque_no")?.Trim(),
                                    PaidDate = SafeGetDateTime(reader, "paid_date"),
                                    CctName = SafeGetString(reader, "cct_name")?.Trim()
                                });
                            }
                        }
                    }
                }

                Debug.WriteLine($"GetEstimateDetails completed. Records: {list.Count}");
                return list;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetEstimateDetails failed (exception rethrown). costctr={costctr}, fromDate={fromDate}, toDate={toDate}",
                    costctr, fromDate, toDate);
                throw new Exception($"Database operation failed: {ex.Message}", ex);
            }
        }

        // Estimate cost / contingency are counted once per application (an application with
        // several PIVs appears on several rows); PIV amount is summed over every row.
        public CommercialEstimateDetailsTotalsModel CalculateTotals(List<CommercialEstimateDetailsModel> rows)
        {
            rows = rows ?? new List<CommercialEstimateDetailsModel>();
            var perApplication = rows
                .GroupBy(r => r.ApplicationNo ?? string.Empty)
                .Select(g => g.First())
                .ToList();

            return new CommercialEstimateDetailsTotalsModel
            {
                EstimateCost = perApplication.Sum(r => r.EstimateCost ?? 0m),
                Contingency = perApplication.Sum(r => r.Contingency ?? 0m),
                PivAmount = rows.Sum(r => r.PivAmount ?? 0m),
                ApplicationCount = perApplication.Count,
                RecordCount = rows.Count
            };
        }

        // Helper methods for safe data conversion
        private string SafeGetString(OracleDataReader reader, string columnName)
        {
            try
            {
                int ordinal = reader.GetOrdinal(columnName);
                return reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal).ToString();
            }
            catch
            {
                return null;
            }
        }

        private decimal? SafeGetDecimal(OracleDataReader reader, string columnName)
        {
            try
            {
                int ordinal = reader.GetOrdinal(columnName);
                return reader.IsDBNull(ordinal) ? (decimal?)null : Convert.ToDecimal(reader.GetValue(ordinal));
            }
            catch
            {
                return null;
            }
        }

        private DateTime? SafeGetDateTime(OracleDataReader reader, string columnName)
        {
            try
            {
                int ordinal = reader.GetOrdinal(columnName);
                return reader.IsDBNull(ordinal) ? (DateTime?)null : reader.GetDateTime(ordinal);
            }
            catch
            {
                return null;
            }
        }
    }
}
