using System.Web.Http;
using MISReports_Api.DAL.ConstructionNew;
using System;
using System.Threading.Tasks;

namespace MISReports_Api.Controllers.ConstructionNew
{
    [RoutePrefix("api/jobspendinghandover")]
    public class JobsPendingHandoverController : ApiController
    {
        [HttpGet, Route("")]
        public async Task<IHttpActionResult> Get(string costctr, string fundId = null,
            string es = null, string district = null, bool options = false)
        {
            if (string.IsNullOrWhiteSpace(costctr) || !ModelState.IsValid)
                return BadRequest("Select a valid cost center.");

            try
            {
                var data = await new JobsPendingHandoverDAL().Load(costctr, fundId, es, district, options);
                return Ok(new { data });
            }
            catch (Exception ex)
            {
                NLog.LogManager.GetCurrentClassLogger().Error(ex, "Cannot load jobs pending handover");
                return InternalServerError();
            }
        }
    }
}
