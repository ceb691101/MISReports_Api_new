using System;
using System.Web.Http;
using MISReports_Api.DAL;

namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/regionconnectionsummary")]
    public class RegionConnectionSummaryController : ApiController
    {
        private readonly RegionConnectionSummaryDAL _dal = new RegionConnectionSummaryDAL();

        // /api/regionconnectionsummary/{compId}/2026-01-01/2026-01-31
        [HttpGet]
        [Route("{compId}/{fromDate}/{toDate}")]
        public IHttpActionResult GetPath(string compId, string fromDate, string toDate)
        {
            return Execute(compId, fromDate, toDate);
        }

        // /api/regionconnectionsummary?compId=..&fromDate=..&toDate=..
        [HttpGet]
        [Route("")]
        public IHttpActionResult GetQuery(string compId, string fromDate, string toDate)
        {
            return Execute(compId, fromDate, toDate);
        }

        private IHttpActionResult Execute(string compId, string fromDate, string toDate)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(compId))
                    return BadRequest("compId is required.");
                if (string.IsNullOrWhiteSpace(fromDate) || !DateTime.TryParse(fromDate, out DateTime fromDt))
                    return BadRequest("fromDate must be a valid date (e.g., 2026-01-01).");
                if (string.IsNullOrWhiteSpace(toDate) || !DateTime.TryParse(toDate, out DateTime toDt))
                    return BadRequest("toDate must be a valid date (e.g., 2026-01-31).");
                if (toDt < fromDt)
                    return BadRequest("toDate cannot be earlier than fromDate.");

                var data = _dal.GetRegionConnectionSummary(compId.Trim(), fromDt, toDt);

                return Ok(new { data, errorMessage = (string)null });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error in RegionConnectionSummaryController: {ex.Message}\n{ex.StackTrace}");
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get region connection summary.",
                    errorDetails = ex.Message
                });
            }
        }
    }
}
