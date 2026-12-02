using MISReports_Api.DAL;
using System;
using System.Net;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/workinprogressmaintenance")]
    public class WorkInProgressMaintenanceController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly WorkInProgressMaintenanceRepository _repository = new WorkInProgressMaintenanceRepository();

        // QUERY: GET /api/workinprogressmaintenance?costctr=510.30
        [HttpGet]
        [Route("")]
        public Task<IHttpActionResult> GetByQuery([FromUri] string costctr)
        {
            return ExecuteReportAsync(costctr);
        }

        // PATH: GET /api/workinprogressmaintenance/510.30
        [HttpGet]
        [Route("{costctr}")]
        public Task<IHttpActionResult> GetByPath(string costctr)
        {
            return ExecuteReportAsync(costctr);
        }

        private async Task<IHttpActionResult> ExecuteReportAsync(string costctr)
        {
            if (string.IsNullOrWhiteSpace(costctr))
            {
                return Content(HttpStatusCode.BadRequest, new
                {
                    data = (object)null,
                    errorMessage = "Cost center is required."
                });
            }

            try
            {
                var result = await _repository.GetWorkInProgressMaintenance(costctr.Trim());

                return Ok(new
                {
                    data = result,
                    errorMessage = (string)null
                });
            }
            catch (Exception ex)
            {
                logger.Error(ex, "WorkInProgressMaintenance report failed. costctr={costctr}", costctr);
                return Content(HttpStatusCode.InternalServerError, new
                {
                    data = (object)null,
                    errorMessage = "Cannot retrieve Work In Progress Maintenance data."
                });
            }
        }
    }
}
