using System;
using System.Web.Http;
using MISReports_Api.DAL;

namespace MISReports_Api.Controllers
{
    [RoutePrefix("api/ccsuppliermaster")]
    public class CCSupplierMasterController : ApiController
    {
        private readonly CCSupplierMasterDAL _dal = new CCSupplierMasterDAL();

        // /api/ccsuppliermaster/422.40
        [HttpGet]
        [Route("{costCtr}")]
        public IHttpActionResult GetPath(string costCtr)
        {
            return Execute(costCtr);
        }

        // /api/ccsuppliermaster?costCtr=422.40
        [HttpGet]
        [Route("")]
        public IHttpActionResult GetQuery(string costCtr)
        {
            return Execute(costCtr);
        }

        private IHttpActionResult Execute(string costCtr)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(costCtr))
                    return BadRequest("costCtr is required.");

                var data = _dal.GetCCSupplierMaster(costCtr.Trim());

                return Ok(new { data, errorMessage = (string)null });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error in CCSupplierMasterController: {ex.Message}\n{ex.StackTrace}");
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "Cannot get supplier master data.",
                    errorDetails = ex.Message
                });
            }
        }
    }
}
