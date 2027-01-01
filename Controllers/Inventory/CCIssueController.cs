using System;
using System.Globalization;
using System.Linq;
using System.Web.Http;
using MISReports_Api.DAL;

namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/ccissue")]
    public class CCIssueController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly CCIssueDAL _dal = new CCIssueDAL();

        private static readonly string[] DateFormats = { "yyyy/MM/dd", "yyyy-MM-dd" };

        // PATH: /api/ccissue/report/541.00/2026-09-01/2026-12-22
        [HttpGet]
        [Route("report/{costctr}/{fromDate}/{toDate}")]
        public IHttpActionResult GetReport(string costctr, string fromDate, string toDate)
        {
            return ExecuteQuery(costctr, fromDate, toDate);
        }

        // QUERY: /api/ccissue/report?costctr=541.00&fromDate=2026/09/01&toDate=2026/12/22
        [HttpGet]
        [Route("report")]
        public IHttpActionResult GetQuery([FromUri] string costctr = null, [FromUri] string fromDate = null, [FromUri] string toDate = null)
        {
            return ExecuteQuery(costctr, fromDate, toDate);
        }

        private IHttpActionResult ExecuteQuery(string costctr, string fromDate, string toDate)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(costctr))
                    return BadRequest("costctr is required.");

                if (!DateTime.TryParseExact(fromDate?.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsedFromDate))
                    return BadRequest("fromDate is required in yyyy/MM/dd or yyyy-MM-dd format (e.g., 2026/09/01).");

                if (!DateTime.TryParseExact(toDate?.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsedToDate))
                    return BadRequest("toDate is required in yyyy/MM/dd or yyyy-MM-dd format (e.g., 2026/12/22).");

                if (parsedFromDate > parsedToDate)
                    return BadRequest("fromDate cannot be later than toDate.");

                string costCtrTrimmed = costctr.Trim();

                // SQL uses TO_DATE(:param,'yyyy/mm/dd'), so format to match the mask.
                string oracleFromDate = parsedFromDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
                string oracleToDate = parsedToDate.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);

                var data = _dal.GetCCIssue(costCtrTrimmed, oracleFromDate, oracleToDate);

                var summary = new
                {
                    costctr = costCtrTrimmed,
                    fromDate = oracleFromDate,
                    toDate = oracleToDate,
                    totalRecords = data.Count,
                    totalAmount = data.Sum(x => x.Total ?? 0m)
                };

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
                logger.Error(ex, "ExecuteQuery failed. costctr={costctr}, fromDate={fromDate}, toDate={toDate}", costctr, fromDate, toDate);
                System.Diagnostics.Debug.WriteLine($"Error: {ex.Message}\n{ex.StackTrace}");
                return InternalServerError(new Exception($"Database error: {ex.Message}", ex));
            }
        }
    }
}
