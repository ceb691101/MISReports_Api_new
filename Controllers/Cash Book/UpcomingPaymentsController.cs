using MISReports_Api.DAL;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers
{
    // Cash Book \ Upcoming Payments
    [RoutePrefix("api/upcomingpayments")]
    public class UpcomingPaymentsController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private static readonly string[] DateFormats = { "yyyy/MM/dd", "yyyy-MM-dd" };

        private readonly UpcomingPaymentsDAL _dal = new UpcomingPaymentsDAL();

        // GET api/upcomingpayments?curDate=2027/01/01
        [HttpGet]
        [Route("")]
        public async Task<IHttpActionResult> GetReport([FromUri] string curDate)
        {
            if (string.IsNullOrWhiteSpace(curDate) ||
                !DateTime.TryParseExact(curDate.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime dt))
            {
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "curDate must be in yyyy/MM/dd or yyyy-MM-dd format."
                })));
            }

            try
            {
                string formattedDate = dt.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
                var data = await _dal.GetReportAsync(formattedDate);
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data,
                    errorMessage = (string)null
                })));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "UpcomingPaymentsController.GetReport failed");
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot retrieve Upcoming Payments Report.",
                    errorDetails = ex.Message
                })));
            }
        }
    }
}
