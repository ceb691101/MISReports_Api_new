using MISReports_Api.DAL.WorkInProgRepo;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers.WorkInProgController
{
    // Work In Progress \ Soft Close Jobs Province wise
    // GET api/softclosejobsprovincewise?compId=WPS1&fromDate=2026/10/01&toDate=2026/12/22
    [RoutePrefix("api/softclosejobsprovincewise")]
    public class SoftCloseJobsProvinceWiseController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private static readonly string[] DateFormats = { "yyyy/MM/dd", "yyyy-MM-dd" };

        private readonly SoftCloseJobsProvinceWiseDAL _dal = new SoftCloseJobsProvinceWiseDAL();

        [HttpGet]
        [Route("")]
        public async Task<IHttpActionResult> GetReport(
            [FromUri] string compId,
            [FromUri] string fromDate,
            [FromUri] string toDate)
        {
            DateTime fromDt = DateTime.MinValue;
            DateTime toDt = DateTime.MinValue;
            string validationError = null;

            if (string.IsNullOrWhiteSpace(compId))
                validationError = "Province / Company ID is required.";
            else if (string.IsNullOrWhiteSpace(fromDate) ||
                     !DateTime.TryParseExact(fromDate.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out fromDt))
                validationError = "fromDate must be a valid date in yyyy/MM/dd or yyyy-MM-dd format.";
            else if (string.IsNullOrWhiteSpace(toDate) ||
                     !DateTime.TryParseExact(toDate.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out toDt))
                validationError = "toDate must be a valid date in yyyy/MM/dd or yyyy-MM-dd format.";
            else if (toDt.Date < fromDt.Date)
                validationError = "To Date cannot be earlier than From Date.";

            if (validationError != null)
            {
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = validationError
                })));
            }

            try
            {
                var result = await _dal.GetSoftCloseJobsProvinceWise(compId.Trim(), fromDt, toDt);

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = result,
                    compId = compId.Trim(),
                    fromDate = fromDt.ToString("yyyy-MM-dd"),
                    toDate = toDt.ToString("yyyy-MM-dd"),
                    errorMessage = (string)null
                })));
            }
            catch (Exception ex)
            {
                logger.Error(
                    ex,
                    "GetSoftCloseJobsProvinceWise failed. compId={compId}, fromDate={fromDate}, toDate={toDate}",
                    compId,
                    fromDate,
                    toDate);

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get Soft Close Jobs (Province wise) data.",
                    errorDetails = ex.Message
                })));
            }
        }
    }
}
