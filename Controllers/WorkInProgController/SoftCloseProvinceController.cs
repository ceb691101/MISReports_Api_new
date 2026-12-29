using MISReports_Api.DAL.WorkInProgRepo;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers.WorkInProgController
{
    // Work In Progress \ Soft Close as at now (Province wise)
    // GET api/softcloseprovince?compId=WPN
    [RoutePrefix("api/softcloseprovince")]
    public class SoftCloseProvinceController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly SoftCloseProvinceDAL _dal = new SoftCloseProvinceDAL();

        [HttpGet]
        [Route("")]
        public async Task<IHttpActionResult> GetReport([FromUri] string compId)
        {
            if (string.IsNullOrWhiteSpace(compId))
            {
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Province / Company ID is required."
                })));
            }

            try
            {
                var result = await _dal.GetSoftCloseProvince(compId.Trim());

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = result,
                    compId = compId.Trim(),
                    errorMessage = (string)null
                })));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetSoftCloseProvince failed. compId={compId}", compId);

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get Soft Close (Province wise) data.",
                    errorDetails = ex.Message
                })));
            }
        }
    }
}
