using MISReports_Api.DAL.ConstructionNew;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers.ConstructionNew
{
    // Summary of IN Progress Construction jobs (Fund wise)
    // GET api/summaryinprogressfundwise?costctr=600.42&district=   (empty district = all districts)
    [RoutePrefix("api/summaryinprogressfundwise")]
    public class SummaryInProgressFundWiseController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly SummaryInProgressFundWiseDAL _dal = new SummaryInProgressFundWiseDAL();

        [HttpGet]
        [Route("")]
        public async Task<IHttpActionResult> GetReport([FromUri] string costctr, [FromUri] string district = null)
        {
            if (string.IsNullOrWhiteSpace(costctr))
            {
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cost center is required."
                })));
            }

            try
            {
                var result = await _dal.GetSummary(costctr.Trim(), district);

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = result,
                    costctr = costctr.Trim(),
                    district = district?.Trim(),
                    errorMessage = (string)null
                })));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetSummaryInProgressFundWise failed. costctr={costctr}, district={district}", costctr, district);

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get Summary of In Progress Construction Jobs data.",
                    errorDetails = ex.Message
                })));
            }
        }
    }
}
