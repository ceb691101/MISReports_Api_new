
using MISReports_Api.DAL.JobReportProgress;
using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers.JobReportProgress
{
    // Job Progress Reports - CC DocumnetInquirySPS Con (RepIdNo 256)
    // GET api/ccdocumnetinquiryspscon?costctr=501.20&fromDate=2026/01/01&toDate=2026/12/04

    [RoutePrefix("api/ccdocumnetinquiryspscon")]
    public class CCDocumnetInquirySPSConController : ApiController
    {
        private static readonly NLog.Logger logger =
            NLog.LogManager.GetCurrentClassLogger();

        private static readonly string[] DateFormats =
        {
            "yyyy/MM/dd",
            "yyyy-MM-dd"
        };

        private readonly CCDocumnetInquirySPSConDAL _dal =
            new CCDocumnetInquirySPSConDAL();

        [HttpGet]
        [Route("")]
        public async Task<IHttpActionResult> GetCCDocumnetInquirySPSCon(
            [FromUri] string costctr,
            [FromUri] string fromDate,
            [FromUri] string toDate)
        {
            DateTime fromDt;
            DateTime toDt;

            if (string.IsNullOrWhiteSpace(costctr))
            {
                return BadRequestResponse(
                    "Cost center is required.");
            }

            if (string.IsNullOrWhiteSpace(fromDate) ||
                !DateTime.TryParseExact(
                    fromDate.Trim(),
                    DateFormats,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out fromDt))
            {
                return BadRequestResponse(
                    "fromDate must be a valid date in yyyy/MM/dd or yyyy-MM-dd format.");
            }

            if (string.IsNullOrWhiteSpace(toDate) ||
                !DateTime.TryParseExact(
                    toDate.Trim(),
                    DateFormats,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out toDt))
            {
                return BadRequestResponse(
                    "toDate must be a valid date in yyyy/MM/dd or yyyy-MM-dd format.");
            }

            if (toDt.Date < fromDt.Date)
            {
                return BadRequestResponse(
                    "To Date cannot be earlier than From Date.");
            }

            try
            {
                var result = await _dal.GetCCDocumnetInquirySPSCon(
                    costctr.Trim(),
                    fromDt,
                    toDt);

                return Ok(new
                {
                    data = result,
                    fromDate = fromDt.ToString(
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture),
                    toDate = toDt.ToString(
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture),
                    errorMessage = (string)null
                });
            }
            catch (Exception ex)
            {
                string errorDetails = ex.GetBaseException().Message;

                logger.Error(
                    ex,
                    "GetCCDocumnetInquirySPSCon failed. costctr={costctr}, fromDate={fromDate}, toDate={toDate}",
                    costctr,
                    fromDate,
                    toDate);

                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get CC Documnet Inquiry SPS Con data.",
                    errorDetails = errorDetails
                });
            }
        }

        private IHttpActionResult BadRequestResponse(string message)
        {
            return Ok(new
            {
                data = (object)null,
                errorMessage = message
            });
        }
    }
}
