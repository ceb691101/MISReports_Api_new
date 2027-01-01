using MISReports_Api.DAL.WorkInProgRepo;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers.WorkInProgController
{
    // Work In Progress \ C/C wise To be soft closed
    // GET api/cctobesoftclosed?costctr=519.20
    [RoutePrefix("api/cctobesoftclosed")]
    public class CCTobeSoftClosedController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly CCTobeSoftClosedDAL _dal = new CCTobeSoftClosedDAL();

        [HttpGet]
        [Route("")]
        public async Task<IHttpActionResult> GetReport([FromUri] string costctr)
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
                var result = await _dal.GetCCTobeSoftClosed(costctr.Trim());

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = result,
                    costctr = costctr.Trim(),
                    errorMessage = (string)null
                })));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetCCTobeSoftClosed failed. costctr={costctr}", costctr);

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get C/C wise To be soft closed data.",
                    errorDetails = ex.Message
                })));
            }
        }
    }
}
