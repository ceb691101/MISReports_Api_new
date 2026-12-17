using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Http;
using MISReports_Api.DAL;
using MISReports_Api.Models.Accounts;
namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/issuejobsmaintedl")]
    public class IssueJobsMaintEdlController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();
        private readonly IssueJobsMaintEdlDAL _dal = new IssueJobsMaintEdlDAL();
        private const int MAX_RECORDS = 5000;

        // GET: /api/issuejobsmaintedl/report?fromDate=2026-01-01&toDate=2026-01-31&matCode=EBG120007G
        [HttpGet]
        [Route("report")]
        public IHttpActionResult GetReport([FromUri] string fromDate, [FromUri] string toDate, [FromUri] string matCode)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(fromDate) || !DateTime.TryParse(fromDate, out DateTime fromDt))
                    return BadRequest("fromDate must be a valid date (e.g., 2026-01-01).");
                if (string.IsNullOrWhiteSpace(toDate) || !DateTime.TryParse(toDate, out DateTime toDt))
                    return BadRequest("toDate must be a valid date (e.g., 2026-01-31).");
                if (toDt < fromDt)
                    return BadRequest("toDate cannot be earlier than fromDate.");
                if (string.IsNullOrWhiteSpace(matCode))
                    return BadRequest("matCode is required.");

                var data = _dal.GetReport(fromDt.ToString("yyyy/MM/dd"), toDt.ToString("yyyy/MM/dd"), matCode.Trim());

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
                    data,
                    summary = new
                    {
                        fromDate = fromDt.ToString("yyyy-MM-dd"),
                        toDate = toDt.ToString("yyyy-MM-dd"),
                        matCode = matCode.Trim(),
                        totalRecords = data.Count
                    }
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "IssueJobsMaintEdl GetReport failed");
                return InternalServerError(new Exception($"Database error: {ex.Message}", ex));
            }
        }
    }
}
