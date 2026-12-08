using MISReports_Api.DAL;
using MISReports_Api.Models;
using System;
using System.Globalization;
using System.Web.Http;

namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/asdfix")]
    public class StatusChangeController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        // GET /api/asdfix/tables  -> tables the Status Change screen may update
        [HttpGet]
        [Route("tables")]
        public IHttpActionResult GetTables()
        {
            return Ok(new { data = StatusChangeDAL.AllowedTables, errorMessage = (string)null });
        }

        // POST /api/asdfix/statuschange
        // Body: { "asdNo": "123", "tableName": "GLVOCHMT", "documentNo": "...", "status": "3", "epfNo": "012345" }
        [HttpPost]
        [Route("statuschange")]
        public IHttpActionResult ChangeStatus([FromBody] StatusChangeRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!int.TryParse(request.AsdNo?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int asdNo)
                || asdNo < 1 || asdNo > 999999)
                return Ok(Fail("ASD No. must be a whole number from 1 to 999999."));

            if (!StatusChangeDAL.IsAllowedTable(request.TableName))
                return Ok(Fail("Choose a table from the list: " + string.Join(", ", StatusChangeDAL.AllowedTables) + "."));

            string documentNo = request.DocumentNo?.Trim();
            if (string.IsNullOrEmpty(documentNo))
                return Ok(Fail("Document No is required."));
            if (documentNo.Length > 30)
                return Ok(Fail("Document No is too long (30 characters at most)."));

            if (!int.TryParse(request.Status?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int status)
                || status < 0 || status > 9)
                return Ok(Fail("Change Status must be a number from 0 to 9."));

            string epfNo = request.EpfNo?.Trim();
            if (string.IsNullOrEmpty(epfNo) || epfNo.Length > 6)
                return Ok(Fail("Your EPF number is missing. Sign in again and retry."));

            try
            {
                var result = new StatusChangeDAL().ChangeStatus(asdNo, request.TableName, documentNo, status, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "ChangeStatus failed. asdNo={asdNo}, table={table}, docNo={docNo}, status={status}, epfNo={epfNo}",
                    request.AsdNo, request.TableName, request.DocumentNo, request.Status, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "The status could not be changed. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        private static object Fail(string message) => new { data = (object)null, errorMessage = message };
    }
}
