using MISReports_Api.DAL.WorkInProgRepo;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers.WorkInProgController
{
    // Work In Progress \ WIP-both Close & Ongoing
    // GET api/wipbothcloseongoing?costctr=510.20&repyear=2025
    [RoutePrefix("api/wipbothcloseongoing")]
    public class WipBothCloseOngoingController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly WipBothCloseOngoingDAL _dal = new WipBothCloseOngoingDAL();

        [HttpGet]
        [Route("")]
        public async Task<IHttpActionResult> GetReport(
            [FromUri] string costctr,
            [FromUri] string repyear = null,
            [FromUri] string year = null)
        {
            string effectiveYear = !string.IsNullOrWhiteSpace(repyear) ? repyear.Trim() : year?.Trim();
            string validationError = null;

            if (string.IsNullOrWhiteSpace(costctr))
                validationError = "Cost center is required.";
            else if (string.IsNullOrWhiteSpace(effectiveYear) || effectiveYear.Length != 4 || !int.TryParse(effectiveYear, out _))
                validationError = "Year must be a valid 4-digit year.";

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
                var result = await _dal.GetWipBothCloseOngoing(costctr.Trim(), effectiveYear);

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = result,
                    costctr = costctr.Trim(),
                    repyear = effectiveYear,
                    errorMessage = (string)null
                })));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetWipBothCloseOngoing failed. costctr={costctr}, repyear={repyear}", costctr, effectiveYear);

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get WIP Close & Ongoing data.",
                    errorDetails = ex.Message
                })));
            }
        }
    }
}
