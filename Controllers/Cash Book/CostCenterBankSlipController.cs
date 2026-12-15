using MISReports_Api.DAL;
using MISReports_Api.Services.Reporting;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers
{
    // Cost Center Wise Bank Slip
    // GET api/costcenterbankslip?costctr=..&fromDate=2026/11/01&toDate=2026/11/30         -> JSON for the screen
    // GET api/costcenterbankslip/excel?costctr=..&fromDate=2026/11/01&toDate=2026/11/30   -> bank upload .xlsx
    [RoutePrefix("api/costcenterbankslip")]
    public class CostCenterBankSlipController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private static readonly string[] DateFormats = { "yyyy/MM/dd", "yyyy-MM-dd" };

        private readonly CostCenterBankSlipDAL _dal = new CostCenterBankSlipDAL();

        [HttpGet]
        [Route("")]
        public async Task<IHttpActionResult> GetBankSlips(
            [FromUri] string costctr,
            [FromUri] string fromDate,
            [FromUri] string toDate)
        {
            Debug.WriteLine($"API Request received: costctr={costctr}, fromDate={fromDate}, toDate={toDate}");

            string validationError = Validate(costctr, fromDate, toDate, out DateTime fromDt, out DateTime toDt);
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
                var result = await _dal.GetBankSlips(costctr.Trim(), fromDt, toDt);

                var response = new
                {
                    data = result,
                    fromDate = fromDt.ToString("yyyy-MM-dd"),
                    toDate = toDt.ToString("yyyy-MM-dd"),
                    errorMessage = (string)null
                };

                return Ok(JObject.Parse(JsonConvert.SerializeObject(response)));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetBankSlips failed. costctr={costctr}, fromDate={fromDate}, toDate={toDate}",
                    costctr, fromDate, toDate);
                Debug.WriteLine($"Error in API: {ex}");

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get Cost Center Wise Bank Slip data.",
                    errorDetails = ex.Message
                })));
            }
        }

        [HttpGet]
        [Route("excel")]
        public async Task<HttpResponseMessage> GetBankSlipExcel(
            [FromUri] string costctr,
            [FromUri] string fromDate,
            [FromUri] string toDate,
            [FromUri] bool includeHeader = true)
        {
            try
            {
                string validationError = Validate(costctr, fromDate, toDate, out DateTime fromDt, out DateTime toDt);
                if (validationError != null)
                    return Request.CreateErrorResponse(HttpStatusCode.BadRequest, validationError);

                var data = await _dal.GetBankSlips(costctr.Trim(), fromDt, toDt);
                if (data == null || data.Count == 0)
                    return Request.CreateErrorResponse(HttpStatusCode.NotFound, "No bank slip records were found for the selected period.");

                var bytes = BankSlipXlsxWriter.Build(data, includeHeader);

                var response = Request.CreateResponse(HttpStatusCode.OK);
                response.Content = new ByteArrayContent(bytes);
                response.Content.Headers.ContentType =
                    new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
                response.Content.Headers.ContentLength = bytes.Length;
                response.Content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment")
                {
                    FileName = $"Bank_Slip_{costctr.Trim()}_{fromDt:yyyyMMdd}_{toDt:yyyyMMdd}.xlsx"
                };

                return response;
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetBankSlipExcel failed. costctr={costctr}, fromDate={fromDate}, toDate={toDate}",
                    costctr, fromDate, toDate);
                return Request.CreateErrorResponse(HttpStatusCode.InternalServerError, $"Error generating bank slip Excel file: {ex.Message}");
            }
        }

        private static string Validate(string costctr, string fromDate, string toDate, out DateTime fromDt, out DateTime toDt)
        {
            fromDt = DateTime.MinValue;
            toDt = DateTime.MinValue;

            if (string.IsNullOrWhiteSpace(costctr))
                return "Cost center is required.";
            if (string.IsNullOrWhiteSpace(fromDate) ||
                !DateTime.TryParseExact(fromDate.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out fromDt))
                return "fromDate must be a valid date in yyyy/MM/dd format.";
            if (string.IsNullOrWhiteSpace(toDate) ||
                !DateTime.TryParseExact(toDate.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out toDt))
                return "toDate must be a valid date in yyyy/MM/dd format.";
            if (toDt.Date < fromDt.Date)
                return "To Date cannot be earlier than From Date.";
            return null;
        }
    }
}
