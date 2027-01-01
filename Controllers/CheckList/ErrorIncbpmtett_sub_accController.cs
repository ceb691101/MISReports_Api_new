using System;
using System.Globalization;
using System.Linq;
using System.Web.Http;
using MISReports_Api.DAL;

namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/errorincbpmtettsubacc")]
    public class ErrorIncbpmtett_sub_accController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly ErrorIncbpmtett_sub_accDAL _dal = new ErrorIncbpmtett_sub_accDAL();

        // yyyy-MM-dd is safe in a route path; yyyy/MM/dd can only be passed in the query string.
        private static readonly string[] DateFormats = { "yyyy-MM-dd", "yyyy/MM/dd" };

        // PATH: /api/errorincbpmtettsubacc/report/2026-09-01/2026-12-22
        [HttpGet]
        [Route("report/{fromDate}/{toDate}")]
        public IHttpActionResult GetReport(string fromDate, string toDate)
        {
            return ExecuteQuery(fromDate, toDate);
        }

        // QUERY: /api/errorincbpmtettsubacc/report?fromDate=2026/09/01&toDate=2026/12/22
        [HttpGet]
        [Route("report")]
        public IHttpActionResult GetQuery([FromUri] string fromDate = null, [FromUri] string toDate = null)
        {
            return ExecuteQuery(fromDate, toDate);
        }

        private IHttpActionResult ExecuteQuery(string fromDate, string toDate)
        {
            try
            {
                if (!DateTime.TryParseExact(fromDate, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime fromDt))
                    return BadRequest("fromDate is required, in yyyy/MM/dd or yyyy-MM-dd format (e.g., 2026/09/01).");

                if (!DateTime.TryParseExact(toDate, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime toDt))
                    return BadRequest("toDate is required, in yyyy/MM/dd or yyyy-MM-dd format (e.g., 2026/12/22).");

                if (toDt < fromDt)
                    return BadRequest("toDate cannot be earlier than fromDate.");

                // SQL uses TO_DATE(:param,'yyyy/mm/dd'), so format to match the mask.
                var data = _dal.GetErrorIncbpmtett_sub_acc(
                    fromDt.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture),
                    toDt.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture));

                const int MAX_RECORDS = 5000;
                var summary = new
                {
                    fromDate = fromDt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    toDate = toDt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    totalRecords = data.Count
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
                logger.Error(ex, "ExecuteQuery failed. fromDate={fromDate}, toDate={toDate}", fromDate, toDate);
                return InternalServerError(new Exception($"Database error: {ex.Message}", ex));
            }
        }
    }
}
