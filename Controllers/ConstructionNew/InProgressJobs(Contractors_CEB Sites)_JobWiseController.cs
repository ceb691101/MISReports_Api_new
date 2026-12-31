using System;
using System.Linq;
using System.Web.Http;
using MISReports_Api.DAL;

namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/inprogressjobs-contractors-jobwise")]
    public class InProgressJobsJobWiseController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly InProgressJobsJobWiseDAL _dal = new InProgressJobsJobWiseDAL();

        // QUERY: /api/inprogressjobs-contractors-jobwise/report?costCtr=510.00&contractor=&district=COLOMBO&csc=
        [HttpGet]
        [Route("report")]
        public IHttpActionResult GetReport([FromUri] string costCtr, [FromUri] string contractor = "", [FromUri] string district = "", [FromUri] string csc = "")
        {
            try
            {
                if (string.IsNullOrWhiteSpace(costCtr))
                    return BadRequest("costCtr is required.");

                // "ALL" (or blank) matches everything, since the SQL uses
                // TRIM(...) LIKE '%' || TRIM(:param) || '%'.
                string contractorParam = NormalizeAllFilter(contractor);
                string districtParam = NormalizeAllFilter(district);
                string cscParam = NormalizeAllFilter(csc);

                var data = _dal.GetInProgressJobs(costCtr.Trim(), contractorParam, districtParam, cscParam);

                const int MAX_RECORDS = 5000;

                var summary = new
                {
                    costCtr = costCtr.Trim(),
                    contractor = string.IsNullOrEmpty(contractorParam) ? "ALL" : contractorParam,
                    district = string.IsNullOrEmpty(districtParam) ? "ALL" : districtParam,
                    csc = string.IsNullOrEmpty(cscParam) ? "ALL" : cscParam,
                    totalRecords = data.Count,
                    totalStdCost = data.Sum(x => x.StdCost ?? 0m)
                };

                if (data.Count >= MAX_RECORDS)
                {
                    return Ok(new
                    {
                        success = false,
                        message = $"Too many records ({data.Count}). Result capped at {MAX_RECORDS}. Use narrower filters.",
                        data = new object[0],
                        summary
                    });
                }

                return Ok(new
                {
                    success = true,
                    message = data.Any() ? "Data retrieved successfully" : "No records found",
                    data,
                    summary
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetReport failed. costCtr={costCtr}, contractor={contractor}, district={district}, csc={csc}", costCtr, contractor, district, csc);
                System.Diagnostics.Debug.WriteLine($"Error: {ex.Message}\n{ex.StackTrace}");
                return InternalServerError(new Exception($"Database error: {ex.Message}", ex));
            }
        }

        // QUERY: /api/inprogressjobs-contractors-jobwise/filter-options?costCtr=510.00
        [HttpGet]
        [Route("filter-options")]
        public IHttpActionResult GetFilterOptions([FromUri] string costCtr)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(costCtr))
                    return BadRequest("costCtr is required.");

                var data = _dal.GetFilterOptions(costCtr.Trim());

                return Ok(new
                {
                    success = true,
                    message = data.Contractors.Any() || data.Districts.Any()
                        ? "Filter options retrieved successfully"
                        : "No records found",
                    data = new
                    {
                        contractors = data.Contractors,
                        districts = data.Districts
                    }
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetFilterOptions failed. costCtr={costCtr}", costCtr);
                System.Diagnostics.Debug.WriteLine($"Error: {ex.Message}\n{ex.StackTrace}");
                return InternalServerError(new Exception($"Database error: {ex.Message}", ex));
            }
        }

        private static string NormalizeAllFilter(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Trim().Equals("ALL", StringComparison.OrdinalIgnoreCase))
                return string.Empty;
            return value.Trim();
        }
    }
}
