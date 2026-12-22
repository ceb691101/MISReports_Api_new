using MISReports_Api.DAL.ConstructionNew;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers.ConstructionNew
{
    // Construction New \ InProgressJobs(Detail Report)-Jobwise
    // GET api/inprogressjobsdetail?costctr=600.42&fundId=&contractor=&es=
    // GET api/inprogressjobsdetail/filter-options?costctr=600.42
    [RoutePrefix("api/inprogressjobsdetail")]
    public class InProgressJobsDetailController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly InProgressJobsDetailDAL _dal = new InProgressJobsDetailDAL();

        [HttpGet]
        [Route("filter-options")]
        public async Task<IHttpActionResult> GetFilterOptions([FromUri] string costctr = null)
        {
            try
            {
                var options = await _dal.GetFilterOptions(costctr);
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = new
                    {
                        fundIds = options.FundIds,
                        contractors = options.Contractors,
                        esList = options.EsList
                    },
                    errorMessage = (string)null
                })));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetFilterOptions failed. costctr={costctr}", costctr);
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot load filter options.",
                    errorDetails = ex.Message
                })));
            }
        }

        [HttpGet]
        [Route("")]
        public async Task<IHttpActionResult> GetReport(
            [FromUri] string costctr,
            [FromUri] string fundId = null,
            [FromUri] string contractor = null,
            [FromUri] string es = null,
            [FromUri] string district = null,
            [FromUri] string csc = null)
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
                var result = await _dal.GetInProgressJobsDetail(
                    costctr.Trim(),
                    fundId,
                    contractor,
                    es,
                    district,
                    csc);

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = result,
                    costctr = costctr.Trim(),
                    fundId = string.IsNullOrWhiteSpace(fundId) ? "ALL" : fundId.Trim(),
                    contractor = string.IsNullOrWhiteSpace(contractor) ? "ALL" : contractor.Trim(),
                    es = string.IsNullOrWhiteSpace(es) ? "ALL" : es.Trim(),
                    errorMessage = (string)null
                })));
            }
            catch (Exception ex)
            {
                logger.Error(
                    ex,
                    "GetInProgressJobsDetail failed. costctr={costctr}, fundId={fundId}, contractor={contractor}, es={es}",
                    costctr,
                    fundId,
                    contractor,
                    es);

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get InProgressJobs Detail data.",
                    errorDetails = ex.Message
                })));
            }
        }
    }
}
