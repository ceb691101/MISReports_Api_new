using MISReports_Api.DAL;
using System;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/workinprogressmonthlyarea")]
    public class WorkInProgressMonthlyAreaController : ApiController
    {
        private readonly WorkInProgressMonthlyAreaDAL _repo = new WorkInProgressMonthlyAreaDAL();

        /// <summary>
        /// Work In Progress monthly detail for a company (region), year and month.
        /// Example: GET api/workinprogressmonthlyarea/DISTO/2026/6
        /// </summary>
        [HttpGet]
        [Route("{compId}/{year}/{month}")]
        public async Task<IHttpActionResult> GetWorkInProgressMonthlyArea(string compId, string year, string month)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(compId))
                    return BadRequest("compId is required.");
                if (string.IsNullOrWhiteSpace(year))
                    return BadRequest("year is required.");
                if (string.IsNullOrWhiteSpace(month))
                    return BadRequest("month is required.");

                var result = await _repo.GetWorkInProgressMonthlyArea(compId.Trim(), year.Trim(), month.Trim());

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
