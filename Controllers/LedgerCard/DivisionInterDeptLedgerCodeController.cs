using MISReports_Api.DAL.LedgerCard;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Threading.Tasks;
using System.Web.Http;

namespace MISReports_Api.Controllers.LedgerCard
{
    // Ledger Card \ Division wise Inter department Ledger Codes
    // GET api/divisioninterdeptledgercodes?compId=DISCO1
    [RoutePrefix("api/divisioninterdeptledgercodes")]
    public class DivisionInterDeptLedgerCodeController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly DivisionInterDeptLedgerCodeDAL _dal = new DivisionInterDeptLedgerCodeDAL();

        [HttpGet]
        [Route("")]
        public async Task<IHttpActionResult> GetReport([FromUri] string compId)
        {
            if (string.IsNullOrWhiteSpace(compId))
            {
                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Division / Company ID is required."
                })));
            }

            try
            {
                var result = await _dal.GetInterDeptLedgerCodes(compId.Trim());

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = result,
                    compId = compId.Trim(),
                    errorMessage = (string)null
                })));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "GetInterDeptLedgerCodes failed. compId={compId}", compId);

                return Ok(JObject.Parse(JsonConvert.SerializeObject(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get Division wise Inter Department Ledger Codes.",
                    errorDetails = ex.Message
                })));
            }
        }
    }
}
