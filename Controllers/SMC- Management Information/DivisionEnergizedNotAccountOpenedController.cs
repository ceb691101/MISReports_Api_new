using System;
using System.Web.Http;
using MISReports_Api.DAL;

namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/divisionenergizednotaccountopened")]
    public class DivisionEnergizedNotAccountOpenedController : ApiController
    {
        private readonly DivisionEnergizedNotAccountOpenedDAL _dal = new DivisionEnergizedNotAccountOpenedDAL();

        // /api/divisionenergizednotaccountopened/{compId}/2026-01-01/2026-01-31
        [HttpGet]
        [Route("{compId}/{fromDate}/{toDate}")]
        public IHttpActionResult GetPath(string compId, string fromDate, string toDate)
        {
            return Execute(compId, fromDate, toDate);
        }

        // /api/divisionenergizednotaccountopened?compId=..&fromDate=..&toDate=..
        [HttpGet]
        [Route("")]
        public IHttpActionResult GetQuery([FromUri] string compId, [FromUri] string fromDate, [FromUri] string toDate)
        {
            return Execute(compId, fromDate, toDate);
        }

        private IHttpActionResult Execute(string compId, string fromDate, string toDate)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(compId))
                    return BadRequest("compId (division) is required.");
                if (string.IsNullOrWhiteSpace(fromDate) || !DateTime.TryParse(fromDate, out DateTime fromDt))
                    return BadRequest("fromDate must be a valid date (e.g., 2026-01-01).");
                if (string.IsNullOrWhiteSpace(toDate) || !DateTime.TryParse(toDate, out DateTime toDt))
                    return BadRequest("toDate must be a valid date (e.g., 2026-01-31).");
                if (toDt < fromDt)
                    return BadRequest("toDate cannot be earlier than fromDate.");

                var data = _dal.GetReport(compId.Trim(), fromDt, toDt);

                return Ok(new { data, errorMessage = (string)null });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error in DivisionEnergizedNotAccountOpenedController: {ex.Message}\n{ex.StackTrace}");
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get energized - not account opened details.",
                    errorDetails = ex.Message
                });
            }
        }
    }
}
