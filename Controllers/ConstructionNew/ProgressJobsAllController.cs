using MISReports_Api.DAL.ConstructionNew;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers.ConstructionNew
{
    // Construction New \ Progress Jobs(All /Excel Sheet Only)
    // GET api/progressjobsall?costctr=600.42&fromNo=1&toNo=100
    [RoutePrefix("api/progressjobsall")]
    public class ProgressJobsAllController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly ProgressJobsAllDAL _dal = new ProgressJobsAllDAL();

        [HttpGet]
        [Route("")]
        public async Task<IHttpActionResult> GetReport(
            [FromUri] string costctr,
            [FromUri] string fromNo,
            [FromUri] string toNo)
        {
            decimal parsedFrom = 0;
            decimal parsedTo = 0;
            string validationError = null;

            if (string.IsNullOrWhiteSpace(costctr))
                validationError = "Cost center is required.";
            else if (string.IsNullOrWhiteSpace(fromNo) ||
                     !decimal.TryParse(fromNo.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out parsedFrom))
                validationError = "From No must be a valid number.";
            else if (string.IsNullOrWhiteSpace(toNo) ||
                     !decimal.TryParse(toNo.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out parsedTo))
                validationError = "To No must be a valid number.";
            else if (parsedTo < parsedFrom)
                validationError = "To No cannot be less than From No.";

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
                var result = await _dal.GetProgressJobsAll(costctr.Trim(), parsedFrom, parsedTo);

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = result,
                    costctr = costctr.Trim(),
                    fromNo = parsedFrom,
                    toNo = parsedTo,
                    errorMessage = (string)null
                })));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetProgressJobsAll failed. costctr={costctr}, fromNo={fromNo}, toNo={toNo}", costctr, fromNo, toNo);

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get Progress Jobs (All) data.",
                    errorDetails = ex.Message
                })));
            }
        }
    }
}
