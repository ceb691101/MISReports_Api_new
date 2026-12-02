using MISReports_Api.DAL;
using MISReports_Api.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers
{
    // Work In Progress As At Now - Area
    [RoutePrefix("api/areaworkinprogress")]
    public class AreaWorkInProgressController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly AreaWorkInProgressRepository _repository = new AreaWorkInProgressRepository();

        [HttpGet]
        [Route("{compId}")]
        public async Task<IHttpActionResult> GetAreaWorkInProgress(string compId)
        {
            Debug.WriteLine($"API Request received for compId: {compId}");

            if (string.IsNullOrWhiteSpace(compId))
            {
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Area (compId) is required."
                })));
            }

            try
            {
                var result = await _repository.GetAreaWorkInProgress(compId.Trim());
                var totals = _repository.CalculateTotals(result);

                var response = new
                {
                    data = result,
                    totals,
                    asAtDate = DateTime.Now.ToString("yyyy-MM-dd"),
                    errorMessage = (string)null
                };

                return Ok(JObject.Parse(JsonConvert.SerializeObject(response)));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetAreaWorkInProgress failed. compId={compId}", compId);
                Debug.WriteLine($"Error in API: {ex}");

                var errorResponse = new
                {
                    data = (object)null,
                    errorMessage = "Cannot get Area Work In Progress data.",
                    errorDetails = ex.Message
                };

                return Ok(JObject.Parse(JsonConvert.SerializeObject(errorResponse)));
            }
        }
    }
}
