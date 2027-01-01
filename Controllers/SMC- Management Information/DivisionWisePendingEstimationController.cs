using MISReports_Api.DAL.SMC__Management_Information;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers.SMC__Management_Information
{
    // SMC - Management Information \ Division wise Pending Estimation
    [RoutePrefix("api/divisionwisependingestimation")]
    public class DivisionWisePendingEstimationController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private static readonly string[] DateFormats = { "yyyy/MM/dd", "yyyy-MM-dd" };

        private readonly DivisionWisePendingEstimationDAL _dal = new DivisionWisePendingEstimationDAL();

        // GET api/divisionwisependingestimation/report?compId=DISCO1&fromDate=2026/09/01&toDate=2026/12/22
        [HttpGet]
        [Route("report")]
        public async Task<IHttpActionResult> GetReport(
            [FromUri] string compId,
            [FromUri] string fromDate,
            [FromUri] string toDate)
        {
            DateTime fromDt = DateTime.MinValue;
            DateTime toDt = DateTime.MinValue;
            string validationError = null;

            if (string.IsNullOrWhiteSpace(compId))
                validationError = "Division / Region ID is required.";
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
                var result = await _dal.GetDivisionWisePendingEstimation(
                    compId.Trim(),
                    fromDt,
                    toDt);

                var response = new
                {
                    data = result,
                    compId = compId.Trim(),
                    fromDate = fromDt.ToString("yyyy-MM-dd"),
                    toDate = toDt.ToString("yyyy-MM-dd"),
                    errorMessage = (string)null
                };

                return Ok(JObject.Parse(JsonConvert.SerializeObject(response)));
            }
            catch (Exception ex)
            {
                logger.Error(
                    ex,
                    "GetDivisionWisePendingEstimation failed. compId={compId}, fromDate={fromDate}, toDate={toDate}",
                    compId,
                    fromDate,
                    toDate);

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get Division Wise Pending Estimation data.",
                    errorDetails = ex.Message
                })));
            }
        }
    }
}
