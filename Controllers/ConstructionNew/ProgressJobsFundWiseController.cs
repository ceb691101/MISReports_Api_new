using MISReports_Api.DAL.ConstructionNew;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers.ConstructionNew
{
    // Job Progress Reports \ Progress Jobs Fund Wise
    // GET api/progressjobsfundwise?costctr=600.42&fromNo=1&toNo=100
    [RoutePrefix("api/progressjobsfundwise")]
    public class ProgressJobsFundWiseController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly ProgressJobsFundWiseDAL _dal = new ProgressJobsFundWiseDAL();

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
                var result = await _dal.GetProgressJobsFundWise(costctr.Trim(), parsedFrom, parsedTo);

                var response = new
                {
                    data = result,
                    costctr = costctr.Trim(),
                    fromNo = parsedFrom,
                    toNo = parsedTo,
                    errorMessage = (string)null
                };

                return Ok(JObject.Parse(JsonConvert.SerializeObject(response)));
            }
            catch (Exception ex)
            {
                logger.Error(
                    ex,
                    "GetProgressJobsFundWise failed. costctr={costctr}, fromNo={fromNo}, toNo={toNo}",
                    costctr,
                    fromNo,
                    toNo);

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get Progress Jobs Fund Wise data.",
                    errorDetails = ex.Message
                })));
            }
        }
    }
}
