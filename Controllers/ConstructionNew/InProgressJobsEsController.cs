using MISReports_Api.DAL.ConstructionNew;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers.ConstructionNew
{
    // Construction New \ InProgressJobs(ES)-Jobwise
    // GET api/inprogressjobses?costctr=600.42&es=
    // GET api/inprogressjobses/es-options?costctr=600.42
    [RoutePrefix("api/inprogressjobses")]
    public class InProgressJobsEsController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly InProgressJobsEsDAL _dal = new InProgressJobsEsDAL();

        [HttpGet]
        [Route("es-options")]
        public async Task<IHttpActionResult> GetEsOptions([FromUri] string costctr)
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
                var result = await _dal.GetEsOptions(costctr.Trim());
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = result,
                    errorMessage = (string)null
                })));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetEsOptions failed. costctr={costctr}", costctr);
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot load ES options.",
                    errorDetails = ex.Message
                })));
            }
        }

        [HttpGet]
        [Route("")]
        public async Task<IHttpActionResult> GetReport(
            [FromUri] string costctr,
            [FromUri] string es = null)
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
                var result = await _dal.GetInProgressJobsEs(costctr.Trim(), es);
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = result,
                    costctr = costctr.Trim(),
                    es = string.IsNullOrWhiteSpace(es) ? "ALL" : es.Trim(),
                    errorMessage = (string)null
                })));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetInProgressJobsEs failed. costctr={costctr}, es={es}", costctr, es);
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get InProgressJobs (ES) data.",
                    errorDetails = ex.Message
                })));
            }
        }
    }
}
