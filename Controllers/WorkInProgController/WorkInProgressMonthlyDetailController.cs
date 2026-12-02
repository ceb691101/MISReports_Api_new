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
    // Work in Progress - Monthly Detail
    // GET api/workinprogressmonthlydetail?costctr=XXX&year=2026&startMonth=5&endMonth=6
    [RoutePrefix("api/workinprogressmonthlydetail")]
    public class WorkInProgressMonthlyDetailController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly WorkInProgressMonthlyDetailRepository _repository = new WorkInProgressMonthlyDetailRepository();

        [HttpGet]
        [Route("")]
        public async Task<IHttpActionResult> GetMonthlyDetail(
            [FromUri] string costctr,
            [FromUri] int year,
            [FromUri] int startMonth,
            [FromUri] int endMonth)
        {
            Debug.WriteLine($"API Request received: costctr={costctr}, year={year}, months={startMonth}-{endMonth}");

            string validationError = null;
            if (string.IsNullOrWhiteSpace(costctr))
                validationError = "Cost center is required.";
            else if (year <= 0)
                validationError = "Year is required.";
            else if (startMonth < 1 || startMonth > 13 || endMonth < 1 || endMonth > 13)
                validationError = "Months must be between 1 and 13.";
            else if (endMonth < startMonth)
                validationError = "Month To cannot be before Month From.";

            if (validationError != null)
            {
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = validationError
                })));
            }

            try
            {
                var result = await _repository.GetMonthlyDetail(costctr.Trim(), year, startMonth, endMonth);
                var totals = _repository.CalculateTotals(result);

                var response = new
                {
                    data = result,
                    totals,
                    errorMessage = (string)null
                };

                return Ok(JObject.Parse(JsonConvert.SerializeObject(response)));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetMonthlyDetail failed. costctr={costctr}, year={year}, startMonth={startMonth}, endMonth={endMonth}",
                    costctr, year, startMonth, endMonth);
                Debug.WriteLine($"Error in API: {ex}");

                var errorResponse = new
                {
                    data = (object)null,
                    errorMessage = "Cannot get Work in Progress Monthly Detail data.",
                    errorDetails = ex.Message
                };

                return Ok(JObject.Parse(JsonConvert.SerializeObject(errorResponse)));
            }
        }
    }
}
