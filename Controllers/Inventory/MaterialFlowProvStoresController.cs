using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Http;
using MISReports_Api.DAL;
using MISReports_Api.Models.Accounts;
namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/materialflowprovstores")]
    public class MaterialFlowProvStoresController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();
        private readonly MaterialFlowProvStoresDAL _dal = new MaterialFlowProvStoresDAL();
        private const int MAX_RECORDS = 5000;

        // GET: /api/materialflowprovstores/report?fromDate=2025-12-01&toDate=2026-12-15&costCtr=510.11&subAc=520.10&matCode=EBG120007G
        [HttpGet]
        [Route("report")]
        public IHttpActionResult GetReport(
            [FromUri] string fromDate, [FromUri] string toDate, [FromUri] string costCtr,
            [FromUri] string subAc, [FromUri] string matCode)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(fromDate) || !DateTime.TryParse(fromDate, out DateTime fromDt))
                    return BadRequest("fromDate must be a valid date (e.g., 2025-12-01).");
                if (string.IsNullOrWhiteSpace(toDate) || !DateTime.TryParse(toDate, out DateTime toDt))
                    return BadRequest("toDate must be a valid date (e.g., 2026-12-15).");
                if (toDt < fromDt)
                    return BadRequest("toDate cannot be earlier than fromDate.");
                if (string.IsNullOrWhiteSpace(costCtr))
                    return BadRequest("costCtr is required.");
                if (string.IsNullOrWhiteSpace(subAc))
                    return BadRequest("subAc (issued cost center) is required.");
                if (string.IsNullOrWhiteSpace(matCode))
                    return BadRequest("matCode is required.");

                var data = _dal.GetReport(
                    fromDt.ToString("yyyy/MM/dd"), toDt.ToString("yyyy/MM/dd"),
                    costCtr.Trim(), subAc.Trim(), matCode.Trim());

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
                        costCtr = costCtr.Trim(),
                        subAc = subAc.Trim(),
                        matCode = matCode.Trim(),
                        totalRecords = data.Count
                    }
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "MaterialFlowProvStores GetReport failed");
                return InternalServerError(new Exception($"Database error: {ex.Message}", ex));
            }
        }
    }
}
