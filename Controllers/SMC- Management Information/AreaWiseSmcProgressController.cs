using MISReports_Api.DAL.SMC__Management_Information;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers.SMC__Management_Information
{
    // SMC - Management Information \ Area wise SMC Progress Report
    [RoutePrefix("api/areawisesmcprogress")]
    public class AreaWiseSmcProgressController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private static readonly string[] DateFormats = { "yyyy/MM/dd", "yyyy-MM-dd" };

        private readonly AreaWiseSmcProgressDAL _dal = new AreaWiseSmcProgressDAL();

        // GET api/areawisesmcprogress?compId=DEHIWA&fromDate=2026/10/01&toDate=2026/10/10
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
                validationError = "Unit (Area) ID is required.";
            else if (string.IsNullOrWhiteSpace(fromDate) ||
                     !DateTime.TryParseExact(fromDate.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out fromDt))
                validationError = "fromDate must be in yyyy/MM/dd or yyyy-MM-dd format.";
            else if (string.IsNullOrWhiteSpace(toDate) ||
                     !DateTime.TryParseExact(toDate.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out toDt))
                validationError = "toDate must be in yyyy/MM/dd or yyyy-MM-dd format.";
            else if (fromDt > toDt)
                validationError = "fromDate cannot be after toDate.";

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
                string formattedFrom = fromDt.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
                string formattedTo = toDt.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);

                var data = await _dal.GetReportAsync(compId.Trim(), formattedFrom, formattedTo);
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data,
                    errorMessage = (string)null
                })));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "AreaWiseSmcProgressController.GetReport failed");
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot retrieve Area wise SMC Progress Report.",
                    errorDetails = ex.Message
                })));
            }
        }
    }
}
