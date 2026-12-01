using MISReports_Api.DAL;
using System;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/maintenanceworkinprogress")]
    public class MaintenanceWorkInProgressController : ApiController
    {
        private readonly MaintenanceWorkInProgressRepository _repo = new MaintenanceWorkInProgressRepository();

        [HttpGet]
        [Route("{costCtr}/{year}/{month}")]
        public async Task<IHttpActionResult> GetMaintenanceWorkInProgress(string costCtr, string year, string month)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(costCtr))
                    return BadRequest("costCtr is required.");
                if (string.IsNullOrWhiteSpace(year))
                    return BadRequest("year is required.");
                if (string.IsNullOrWhiteSpace(month))
                    return BadRequest("month is required.");

                var result = await _repo.GetMaintenanceWorkInProgress(costCtr.Trim(), year.Trim(), month.Trim());

                return Ok(new
                {
                    data = result,
                    errorMessage = (string)null
                });
            }
            catch (Exception ex)
            {
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = ex.Message
                });
            }
        }
    }
}
