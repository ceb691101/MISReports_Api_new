using MISReports_Api.DAL;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers
{
    // Cash Book \ Up Coming Payments Grater than 20 Millions (Charts)
    [RoutePrefix("api/upcomingpayments20m")]
    public class UpcomingPayments20MController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private static readonly string[] DateFormats = { "yyyy/MM/dd", "yyyy-MM-dd" };

        private readonly UpcomingPayments20MDAL _dal = new UpcomingPayments20MDAL();

        // GET api/upcomingpayments20m?curDate=2026/08/01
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
                    businessUnitChart = (object)null,
                    errorMessage = "curDate must be in yyyy/MM/dd or yyyy-MM-dd format."
                })));
            }

            try
            {
                string formattedDate = dt.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
                var result = await _dal.GetReportAsync(formattedDate);
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = result.Rows,
                    businessUnitChart = result.BusinessUnitChart,
                    errorMessage = (string)null
                })));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "UpcomingPayments20MController.GetReport failed");
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    businessUnitChart = (object)null,
                    errorMessage = "Cannot retrieve Upcoming Payments > 20 Millions Report.",
                    errorDetails = ex.Message
                })));
            }
        }
    }
}
