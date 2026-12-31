using System;
using System.Linq;
using System.Web.Http;
using MISReports_Api.DAL;
namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/systemadmininquiry")]
    public class SystemAdminInquiryController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly SystemAdminInquiryDAL _dal = new SystemAdminInquiryDAL();

        // PATH: /api/systemadmininquiry/report/541.00
        [HttpGet]
        [Route("report/{costCtr}")]
        public IHttpActionResult GetReport(string costCtr)
        {
            return ExecuteQuery(costCtr);
        }

        // QUERY: /api/systemadmininquiry/report?costctr=541.00
        [HttpGet]
        [Route("report")]
        public IHttpActionResult GetQuery([FromUri] string costCtr = null)
        {
            return ExecuteQuery(costCtr);
        }

        private IHttpActionResult ExecuteQuery(string costCtr)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(costCtr))
                    return BadRequest("costCtr is required.");

                var data = _dal.GetSystemAdminInquiry(costCtr.Trim());

                const int MAX_RECORDS = 5000;
                var summary = new
                {
                    costCtr = costCtr.Trim(),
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
                logger.Error(ex, "ExecuteQuery failed. costCtr={costCtr}", costCtr);
                System.Diagnostics.Debug.WriteLine($"Error: {ex.Message}\n{ex.StackTrace}");
                return InternalServerError(new Exception($"Database error: {ex.Message}", ex));
            }
        }
    }
}
