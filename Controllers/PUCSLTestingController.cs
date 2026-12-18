using MISReports_Api.DAL.PUCSLReports.PUCSLSolarConnection;
using MISReports_Api.Models.PUCSLReports.PUCSLSolarConnection;
using Newtonsoft.Json.Linq;
using System;
using System.Web.Http;

namespace MISReports_Api.Controllers
{
    // Independent endpoints for the PUCSL Testing navigation report copies.
    [RoutePrefix("api")]
    public class PUCSLTestingController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();
        private readonly FixedSolarDataTestingDao _fixedDao = new FixedSolarDataTestingDao();
        private readonly VariableSolarDataTestingDao _variableDao = new VariableSolarDataTestingDao();
        private readonly SolarConnectionSummaryDifferentDao _differentDao = new SolarConnectionSummaryDifferentDao();

        [HttpPost]
        [Route("pucsl-testing/solarConnections")]
        public IHttpActionResult GetSolarData([FromBody] PUCSLRequest request)
        {
            if (request == null)
                return Ok(JObject.FromObject(new { data = (object)null, errorMessage = "Request body is required." }));
            if (string.IsNullOrWhiteSpace(request.BillCycle))
                return Ok(JObject.FromObject(new { data = (object)null, errorMessage = "BillCycle is required." }));
            if ((request.ReportCategory == PUCSLReportCategory.Province || request.ReportCategory == PUCSLReportCategory.Region) &&
                string.IsNullOrWhiteSpace(request.TypeCode))
                return Ok(JObject.FromObject(new { data = (object)null, errorMessage = "TypeCode is required for Province or Region." }));

            try
            {
                switch (request.ReportType)
                {
                    case PUCSLReportType.FixedSolarData:
                        return Ok(JObject.FromObject(new { data = _fixedDao.GetFixedSolarDataTestingReport(request), errorMessage = (string)null }));
                    case PUCSLReportType.VariableSolarData:
                        return Ok(JObject.FromObject(new { data = _variableDao.GetVariableSolarDataTestingReport(request), errorMessage = (string)null }));
                    case PUCSLReportType.SolarConnectionSummaryDifferent:
                        // RepIdNo 257 - Solar Connection Summary (Different)
                        return Ok(JObject.FromObject(new { data = _differentDao.GetReport(request), errorMessage = (string)null }));
                    default:
                        return Ok(JObject.FromObject(new { data = (object)null, errorMessage = "Only FixedSolarData and VariableSolarData are available in PUCSL Testing." }));
                }
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                logger.Error(ex, "PUCSL Testing report request failed. request={@request}", request);
                return Content(System.Net.HttpStatusCode.InternalServerError, new
                {
                    data = (object)null,
                    errorMessage = "Cannot retrieve the PUCSL Testing report. Please try again."
                });
            }
        }
    }
}
