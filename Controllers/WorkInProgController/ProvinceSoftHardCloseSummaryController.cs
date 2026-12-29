using System;
using System.Web.Http;
using MISReports_Api.DAL;

namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/provincesofthardclosesummary")]
    public class ProvinceSoftHardCloseSummaryController : ApiController
    {
        private readonly ProvinceSoftHardCloseSummaryDAL _dal = new ProvinceSoftHardCloseSummaryDAL();

        // /api/provincesofthardclosesummary/{compId}
        [HttpGet]
        [Route("{compId}")]
        public IHttpActionResult GetPath(string compId)
        {
            return Execute(compId);
        }

        // /api/provincesofthardclosesummary?compId=..
        [HttpGet]
        [Route("")]
        public IHttpActionResult GetQuery([FromUri] string compId)
        {
            return Execute(compId);
        }

        private IHttpActionResult Execute(string compId)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(compId))
                    return BadRequest("compId (province) is required.");

                var data = _dal.GetReport(compId.Trim());

                return Ok(new { data, errorMessage = (string)null });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error in ProvinceSoftHardCloseSummaryController: {ex.Message}\n{ex.StackTrace}");
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get soft/hard close summary.",
                    errorDetails = ex.Message
                });
            }
        }
    }
}
