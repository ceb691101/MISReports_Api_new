using System;
using System.Linq;
using System.Web.Http;
using MISReports_Api.DAL;

namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/constructioncompletedperiodical")]
    public class ConstructionCompletedPeriodicalController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();
        private readonly ConstructionCompletedPeriodicalDAL _dal = new ConstructionCompletedPeriodicalDAL();
        private const int MAX_RECORDS = 5000;

        // GET: /api/constructioncompletedperiodical/report?costCtr=600.42&fundId=CEB&contractor=&es=&district=&fromDate=2026-01-01&toDate=2026-12-16
        [HttpGet]
        [Route("report")]
        public IHttpActionResult GetReport(
            [FromUri] string costCtr, [FromUri] string fromDate, [FromUri] string toDate,
            [FromUri] string fundId = null, [FromUri] string contractor = null,
            [FromUri] string es = null, [FromUri] string district = null)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(costCtr))
                    return BadRequest("costCtr is required.");
                if (string.IsNullOrWhiteSpace(fromDate) || !DateTime.TryParse(fromDate, out DateTime fromDt))
                    return BadRequest("fromDate must be a valid date (e.g., 2026-01-01).");
                if (string.IsNullOrWhiteSpace(toDate) || !DateTime.TryParse(toDate, out DateTime toDt))
                    return BadRequest("toDate must be a valid date (e.g., 2026-12-16).");
                if (toDt < fromDt)
                    return BadRequest("toDate cannot be earlier than fromDate.");

                var data = _dal.GetReport(
                    costCtr.Trim(), (fundId ?? "").Trim(), (contractor ?? "").Trim(), (es ?? "").Trim(),
                    (district ?? "").Trim(), fromDt.ToString("yyyy/MM/dd"), toDt.ToString("yyyy/MM/dd"));

                if (data.Count >= MAX_RECORDS)
                {
                    return Ok(new
                    {
                        success = false,
                        message = $"Too many records ({data.Count}). Use narrower filters.",
                        data = new object[0]
                    });
                }

                return Ok(new
                {
                    success = true,
                    message = data.Any() ? "Data retrieved successfully" : "No records found",
                    data
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "ConstructionCompletedPeriodical GetReport failed");
                return InternalServerError(new Exception($"Database error: {ex.Message}", ex));
            }
        }
    }
}
