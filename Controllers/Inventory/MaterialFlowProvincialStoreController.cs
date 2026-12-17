using System;
using System.Linq;
using System.Web.Http;
using MISReports_Api.DAL;

namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/materialflowprovincialstore")]
    public class MaterialFlowProvincialStoreController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly MaterialFlowProvincialStoreDAL _dal = new MaterialFlowProvincialStoreDAL();

        private const int MAX_RECORDS = 5000;

        // GET /api/materialflowprovincialstore/report?matCode=CN&costCtr=510.00&fromDate=2026-01-01&toDate=2026-07-31
        [HttpGet]
        [Route("report")]
        public IHttpActionResult GetReport(
            [FromUri] string matCode,
            [FromUri] string costCtr,
            [FromUri] string fromDate,
            [FromUri] string toDate)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(matCode))
                    return BadRequest("matCode is required.");
                if (string.IsNullOrWhiteSpace(costCtr))
                    return BadRequest("costCtr is required.");
                if (string.IsNullOrWhiteSpace(fromDate) || !DateTime.TryParse(fromDate, out DateTime fromDt))
                    return BadRequest("fromDate must be a valid date (e.g., 2026-01-01).");
                if (string.IsNullOrWhiteSpace(toDate) || !DateTime.TryParse(toDate, out DateTime toDt))
                    return BadRequest("toDate must be a valid date (e.g., 2026-07-31).");
                if (toDt < fromDt)
                    return BadRequest("toDate cannot be earlier than fromDate.");

                string mat = matCode.Trim();
                string cc = costCtr.Trim();

                // SQL uses TO_DATE(:param,'yyyy/mm/dd')
                var data = _dal.GetMaterialFlow(mat, cc, fromDt.ToString("yyyy/MM/dd"), toDt.ToString("yyyy/MM/dd"));
                var totalQty = data.Sum(x => x.CommitedCost ?? 0m);

                var summary = new
                {
                    matCode = mat,
                    costCtr = cc,
                    fromDate = fromDt.ToString("yyyy-MM-dd"),
                    toDate = toDt.ToString("yyyy-MM-dd"),
                    totalRecords = data.Count,
                    totalCommitedCost = totalQty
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
                logger.Error(ex, "MaterialFlowProvincialStore failed. matCode={matCode}, costCtr={costCtr}, fromDate={fromDate}, toDate={toDate}", matCode, costCtr, fromDate, toDate);
                return InternalServerError(new Exception($"Database error: {ex.Message}", ex));
            }
        }
    }
}
