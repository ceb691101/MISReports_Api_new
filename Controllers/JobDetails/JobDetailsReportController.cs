using MISReports_Api.DAL.JobDetails;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers.JobDetails
{
    // Job Details
    [RoutePrefix("api/jobdetails")]
    public class JobDetailsReportController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private static readonly string[] DateFormats = { "yyyy/MM/dd", "yyyy-MM-dd" };

        private readonly JobDetailsReportDAL _dal = new JobDetailsReportDAL();

        // GET api/jobdetails/fundids
        [HttpGet]
        [Route("fundids")]
        public async Task<IHttpActionResult> GetFundIds()
        {
            try
            {
                var data = await _dal.GetFundIds();
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data,
                    errorMessage = (string)null
                })));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetFundIds failed");
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot retrieve Fund IDs.",
                    errorDetails = ex.Message
                })));
            }
        }

        // GET api/jobdetails/categories
        [HttpGet]
        [Route("categories")]
        public async Task<IHttpActionResult> GetCategoryCodes()
        {
            try
            {
                var data = await _dal.GetCategoryCodes();
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data,
                    errorMessage = (string)null
                })));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetCategoryCodes failed");
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot retrieve Category Codes.",
                    errorDetails = ex.Message
                })));
            }
        }

        // GET api/jobdetails/report?costctr=600.42&fromDate=2026/01/01&toDate=2026/12/01&fundId=&catCd=
        [HttpGet]
        [Route("report")]
        public async Task<IHttpActionResult> GetReport(
            [FromUri] string costctr,
            [FromUri] string fromDate,
            [FromUri] string toDate,
            [FromUri] string fundId = null,
            [FromUri] string catCd = null)
        {
            DateTime fromDt = DateTime.MinValue;
            DateTime toDt = DateTime.MinValue;
            string validationError = null;

            if (string.IsNullOrWhiteSpace(costctr))
                validationError = "Cost center is required.";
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
                var result = await _dal.GetJobDetails(costctr.Trim(), fromDt, toDt, fundId, catCd);

                var response = new
                {
                    data = result,
                    costctr = costctr.Trim(),
                    fromDate = fromDt.ToString("yyyy-MM-dd"),
                    toDate = toDt.ToString("yyyy-MM-dd"),
                    fundId = string.IsNullOrWhiteSpace(fundId) ? "ALL" : fundId.Trim(),
                    catCd = string.IsNullOrWhiteSpace(catCd) ? "ALL" : catCd.Trim(),
                    errorMessage = (string)null
                };

                return Ok(JObject.Parse(JsonConvert.SerializeObject(response)));
            }
            catch (Exception ex)
            {
                logger.Error(
                    ex,
                    "GetJobDetails failed. costctr={costctr}, fromDate={fromDate}, toDate={toDate}, fundId={fundId}, catCd={catCd}",
                    costctr,
                    fromDate,
                    toDate,
                    fundId,
                    catCd);

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get Job Details data.",
                    errorDetails = ex.Message
                })));
            }
        }
    }
}
