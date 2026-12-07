using MISReports_Api.DAL;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers
{
    // Commercial Estimate Details
    // GET api/commercialestimatedetails?costctr=S01.00&fromDate=2026/01/01&toDate=2026/01/31
    [RoutePrefix("api/commercialestimatedetails")]
    public class CommercialEstimateDetailsController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private static readonly string[] DateFormats = { "yyyy/MM/dd", "yyyy-MM-dd" };

        private readonly CommercialEstimateDetailsDAL _dal = new CommercialEstimateDetailsDAL();

        [HttpGet]
        [Route("")]
        public async Task<IHttpActionResult> GetEstimateDetails(
            [FromUri] string costctr,
            [FromUri] string fromDate,
            [FromUri] string toDate)
        {
            Debug.WriteLine($"API Request received: costctr={costctr}, fromDate={fromDate}, toDate={toDate}");

            DateTime fromDt = DateTime.MinValue, toDt = DateTime.MinValue;
            string validationError = null;

            if (string.IsNullOrWhiteSpace(costctr))
                validationError = "Cost center is required.";
            else if (string.IsNullOrWhiteSpace(fromDate) ||
                     !DateTime.TryParseExact(fromDate.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out fromDt))
                validationError = "fromDate must be a valid date in yyyy/MM/dd format.";
            else if (string.IsNullOrWhiteSpace(toDate) ||
                     !DateTime.TryParseExact(toDate.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out toDt))
                validationError = "toDate must be a valid date in yyyy/MM/dd format.";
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
                var result = await _dal.GetEstimateDetails(costctr.Trim(), fromDt, toDt);
                var totals = _dal.CalculateTotals(result);

                var response = new
                {
                    data = result,
                    totals,
                    fromDate = fromDt.ToString("yyyy-MM-dd"),
                    toDate = toDt.ToString("yyyy-MM-dd"),
                    errorMessage = (string)null
                };

                return Ok(JObject.Parse(JsonConvert.SerializeObject(response)));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetEstimateDetails failed. costctr={costctr}, fromDate={fromDate}, toDate={toDate}",
                    costctr, fromDate, toDate);
                Debug.WriteLine($"Error in API: {ex}");

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get Commercial Estimate Details data.",
                    errorDetails = ex.Message
                })));
            }
        }
    }
}
