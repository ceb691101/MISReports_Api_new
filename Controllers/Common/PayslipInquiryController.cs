using System;
using System.Linq;
using System.Web.Http;
using MISReports_Api.DAL;

namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/payslipinquiry")]
    public class PayslipInquiryController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly PayslipInquiryDAL _dal = new PayslipInquiryDAL();

        // The document number contains '/', so it is passed as a query-string value:
        // /api/payslipinquiry/report?paySlip=510.00/PSO/26/0001
        [HttpGet]
        [Route("report")]
        public IHttpActionResult GetReport([FromUri] string paySlip)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(paySlip))
                    return BadRequest("paySlip is required.");

                var data = _dal.GetPayslipInquiry(paySlip.Trim());

                return Ok(new
                {
                    success = true,
                    message = data.Any() ? "Data retrieved successfully" : "No records found",
                    data,
                    summary = new { paySlip = paySlip.Trim(), totalRecords = data.Count }
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetReport failed. paySlip={paySlip}", paySlip);
                return InternalServerError(new Exception($"Database error: {ex.Message}", ex));
            }
        }
    }
}
