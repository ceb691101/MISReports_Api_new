using System;
using System.Web.Http;
using MISReports_Api.DAL;

namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/annualbudgetopex")]
    public class AnnualBudgetOpexController : ApiController
    {
        private readonly AnnualBudgetOpexDAL _dal = new AnnualBudgetOpexDAL();

        // /api/annualbudgetopex/{costctr}/{year}/{month}   e.g. /api/annualbudgetopex/510.00/2026/12
        [HttpGet]
        [Route("{costctr}/{year:int}/{month:int}")]
        public IHttpActionResult GetPath(string costctr, int year, int month)
        {
            return Execute(costctr, year, month);
        }

        // /api/annualbudgetopex?costctr=510.00&year=2026&month=12
        [HttpGet]
        [Route("")]
        public IHttpActionResult GetQuery([FromUri] string costctr, [FromUri] int? year, [FromUri] int? month)
        {
            return Execute(costctr, year ?? 0, month ?? 0);
        }

        private IHttpActionResult Execute(string costctr, int year, int month)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(costctr))
                    return BadRequest("costctr is required.");
                if (year < 1900 || year > 2999)
                    return BadRequest("year must be a valid year (e.g., 2026).");
                if (month < 1 || month > 12)
                    return BadRequest("month must be between 1 and 12.");

                var data = _dal.GetReport(costctr.Trim(), year, month);

                return Ok(new { data, errorMessage = (string)null });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error in AnnualBudgetOpexController: {ex.Message}\n{ex.StackTrace}");
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get annual budget (OPEX) details.",
                    errorDetails = ex.Message
                });
            }
        }
    }
}
