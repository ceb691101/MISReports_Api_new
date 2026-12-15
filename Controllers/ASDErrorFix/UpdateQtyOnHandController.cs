using MISReports_Api.DAL;
using MISReports_Api.Models;
using System;
using System.Globalization;
using System.Web.Http;

namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/asdfix")]
    public class UpdateQtyOnHandController : ApiController
    {
        private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

        private const int MaxCodeLength = 30;

        // POST /api/asdfix/inwrhmtmqtyonhand
        // Body: { "asdNo": "123", "materialCode": "20102", "deptId": "420.11", "gradeCode": "NEW",
        //         "warehouseCode": "NCP A-C", "epfNo": "035838" }
        [HttpPost]
        [Route("inwrhmtmqtyonhand")]
        public IHttpActionResult UpdateQuantityOnHand([FromBody] UpdateQtyOnHandRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!int.TryParse(request.AsdNo?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int asdNo)
                || asdNo < 1 || asdNo > 999999)
                return Ok(Fail("ASD No. must be a whole number from 1 to 999999."));

            string materialCode = request.MaterialCode?.Trim();
            string deptId = request.DeptId?.Trim();
            string gradeCode = request.GradeCode?.Trim();
            string warehouseCode = request.WarehouseCode?.Trim();

            string error = CheckCode(materialCode, "Material Code")
                        ?? CheckCode(deptId, "CSC No.")
                        ?? CheckCode(gradeCode, "Grade Code")
                        ?? CheckCode(warehouseCode, "Warehouse Code");
            if (error != null)
                return Ok(Fail(error));

            string epfNo = request.EpfNo?.Trim();
            if (string.IsNullOrEmpty(epfNo) || epfNo.Length > 6)
                return Ok(Fail("Your EPF number is missing. Sign in again and retry."));

            try
            {
                var result = new UpdateQtyOnHandDAL().UpdateQuantityOnHand(asdNo, materialCode, deptId, gradeCode, warehouseCode, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (UpdateQtyOnHandException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "UpdateQuantityOnHand failed. asdNo={asdNo}, mat={mat}, dept={dept}, grade={grade}, wrh={wrh}, epfNo={epfNo}",
                    request.AsdNo, request.MaterialCode, request.DeptId, request.GradeCode, request.WarehouseCode, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "The quantity on hand could not be updated. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        private static string CheckCode(string value, string label)
        {
            if (string.IsNullOrEmpty(value))
                return label + " is required.";
            if (value.Length > MaxCodeLength)
                return label + " is too long (" + MaxCodeLength + " characters at most).";
            return null;
        }

        private static object Fail(string message) => new { data = (object)null, errorMessage = message };
    }
}
