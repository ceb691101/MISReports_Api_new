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

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!StatusChangeDAL.IsAllowedTable(request.TableName))
                return Ok(Fail("Choose a table from the list: " + string.Join(", ", StatusChangeDAL.AllowedTables) + "."));

            if (!TryRequireCode(request.DocumentNo, "Document No", out string documentNo, out error))
                return Ok(Fail(error));

            if (!TryParseStatus(request.Status, "Change Status", out int status, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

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
                return Ok(ServerError(ex));
            }
        }

        // POST /api/asdfix/inwrhmtmstatus
        // Body: { "asdNo": "123", "changeStatus": "2", "materialCode": "...",
        //         "costCenter": "...", "warehouse": "...", "gradeCode": "NEW", "epfNo": "012345" }
        [HttpPost]
        [Route("inwrhmtmstatus")]
        public IHttpActionResult ChangeInwrhmtmStatus([FromBody] InwrhmtmStatusRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!TryParseStatus(request.ChangeStatus, "Change Status", out int changeStatus, out error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.MaterialCode, "Material Code", out string materialCode, out error)
                || !TryRequireCode(request.CostCenter, "Cost Center", out string costCenter, out error)
                || !TryRequireCode(request.Warehouse, "Warehouse", out string warehouse, out error)
                || !TryRequireCode(request.GradeCode, "Grade Code", out string gradeCode, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().ChangeInwrhmtmStatus(asdNo, changeStatus,
                    materialCode, costCenter, warehouse, gradeCode, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "ChangeInwrhmtmStatus failed. asdNo={asdNo}, mat={mat}, dept={dept}, wrh={wrh}, grade={grade}, change={change}, epfNo={epfNo}",
                    request.AsdNo, request.MaterialCode, request.CostCenter, request.Warehouse, request.GradeCode,
                    request.ChangeStatus, request.EpfNo);
                return Ok(ServerError(ex));
            }
        }

        // POST /api/asdfix/fifowarehouse
        // Body: { "asdNo": "123", "warehouse": "...", "documentNo": "...", "epfNo": "012345" }
        [HttpPost]
        [Route("fifowarehouse")]
        public IHttpActionResult ChangeFifoWarehouse([FromBody] FifoWarehouseRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.Warehouse, "Warehouse", out string warehouse, out error)
                || !TryRequireCode(request.DocumentNo, "Document No", out string documentNo, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().ChangeFifoWarehouse(asdNo, warehouse, documentNo, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "ChangeFifoWarehouse failed. asdNo={asdNo}, wrh={wrh}, docNo={docNo}, epfNo={epfNo}",
                    request.AsdNo, request.Warehouse, request.DocumentNo, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "The warehouse could not be changed. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        // POST /api/asdfix/intrhmtrcfrom
        // Body: { "asdNo": "123", "rcFrom": "45", "documentNo": "...", "epfNo": "012345" }
        [HttpPost]
        [Route("intrhmtrcfrom")]
        public IHttpActionResult ChangeIntrhmtRcFrom([FromBody] IntrhmtRcFromRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!long.TryParse(request.RcFrom?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out long rcFrom)
                || request.RcFrom.Trim().Length > 15)
                return Ok(Fail("RC From must be a whole number."));

            if (!TryRequireCode(request.DocumentNo, "Document No", out string documentNo, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().ChangeIntrhmtRcFrom(asdNo, rcFrom, documentNo, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "ChangeIntrhmtRcFrom failed. asdNo={asdNo}, rcFrom={rcFrom}, docNo={docNo}, epfNo={epfNo}",
                    request.AsdNo, request.RcFrom, request.DocumentNo, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "RC From could not be changed. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        // POST /api/asdfix/gltrnsitgen
        // Body: { "asdNo": "123", "gen": "Y", "documentNo": "...", "epfNo": "012345" }
        [HttpPost]
        [Route("gltrnsitgen")]
        public IHttpActionResult ChangeGltrnsitGen([FromBody] GltrnsitGenRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            // GLTRNSIT.GEN is CHAR(1).
            string gen = request.Gen?.Trim();
            if (string.IsNullOrEmpty(gen) || gen.Length != 1)
                return Ok(Fail("Gen must be exactly one character."));

            if (!TryRequireCode(request.DocumentNo, "Document No", out string documentNo, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().ChangeGltrnsitGen(asdNo, gen, documentNo, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "ChangeGltrnsitGen failed. asdNo={asdNo}, gen={gen}, docNo={docNo}, epfNo={epfNo}",
                    request.AsdNo, request.Gen, request.DocumentNo, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "Gen could not be changed. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        // POST /api/asdfix/intrhmtexpsubac
        // Body: { "asdNo": "123", "expCode": "...", "subAccount": "...", "documentNo": "...", "epfNo": "012345" }
        [HttpPost]
        [Route("intrhmtexpsubac")]
        public IHttpActionResult ChangeIntrhmtExpSubAc([FromBody] IntrhmtExpSubAcRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.ExpCode, "Exp Code", out string expCode, out error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.SubAccount, "Sub Account", out string subAccount, out error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.DocumentNo, "Document No", out string documentNo, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().ChangeIntrhmtExpSubAc(asdNo, expCode, subAccount, documentNo, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "ChangeIntrhmtExpSubAc failed. asdNo={asdNo}, expCd={exp}, subAc={sub}, docNo={docNo}, epfNo={epfNo}",
                    request.AsdNo, request.ExpCode, request.SubAccount, request.DocumentNo, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "Exp code and sub account could not be changed. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        // POST /api/asdfix/pctrxrevno
        // Body: { "asdNo": "123", "tableName": "PCTRXDTT", "revisionNo": "2", "documentNo": "...",
        //         "sequenceNo": "1", "epfNo": "012345" }
        [HttpPost]
        [Route("pctrxrevno")]
        public IHttpActionResult ChangePctrxRevNo([FromBody] PctrxRevNoRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!StatusChangeDAL.IsAllowedRevNoTable(request.TableName))
                return Ok(Fail("Table must be PCTRXDTT or PCTRXDMT."));

            // REV_NO is NUMBER(20,0): a whole number of up to 20 digits.
            string revText = request.RevisionNo?.Trim();
            if (string.IsNullOrEmpty(revText) || revText.Length > 20
                || !decimal.TryParse(revText, NumberStyles.None, CultureInfo.InvariantCulture, out decimal revisionNo))
                return Ok(Fail("Revision No must be a whole number of up to 20 digits."));

            if (!TryRequireCode(request.DocumentNo, "Document No", out string documentNo, out error))
                return Ok(Fail(error));

            // SEQ_NO is NUMBER(4,0).
            if (!int.TryParse(request.SequenceNo?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int sequenceNo)
                || sequenceNo > 9999)
                return Ok(Fail("Sequence No must be a whole number from 0 to 9999."));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().ChangePctrxRevNo(asdNo, request.TableName, revisionNo, documentNo, sequenceNo, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "ChangePctrxRevNo failed. asdNo={asdNo}, table={table}, revNo={rev}, docNo={docNo}, seqNo={seq}, epfNo={epfNo}",
                    request.AsdNo, request.TableName, request.RevisionNo, request.DocumentNo, request.SequenceNo, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "Revision No could not be changed. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        // POST /api/asdfix/cancelreturnchequepiv  (ASD Error Fix SMC: Cancel Return Cheque in PIV)
        // Body: { "asdNo": "123", "pivNo": "...", "epfNo": "012345" }
        [HttpPost]
        [Route("cancelreturnchequepiv")]
        public IHttpActionResult CancelReturnChequePiv([FromBody] CancelReturnChequePivRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.PivNo, "PIV No", out string pivNo, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().CancelReturnChequePiv(asdNo, pivNo, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "CancelReturnChequePiv failed. asdNo={asdNo}, pivNo={pivNo}, epfNo={epfNo}",
                    request.AsdNo, request.PivNo, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "The return cheque could not be cancelled. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        // POST /api/asdfix/correctchequenopiv  (ASD Error Fix SMC: Correct Cheque No. in PIV)
        // Body: { "asdNo": "123", "pivNo": "...", "oldChequeNo": "...", "correctChequeNo": "...", "epfNo": "012345" }
        [HttpPost]
        [Route("correctchequenopiv")]
        public IHttpActionResult CorrectChequeNoPiv([FromBody] CorrectChequeNoPivRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.PivNo, "PIV No", out string pivNo, out error)
                || !TryRequireCode(request.OldChequeNo, "Old Cheque No", out string oldChequeNo, out error)
                || !TryRequireCode(request.CorrectChequeNo, "Correct Cheque No", out string correctChequeNo, out error))
                return Ok(Fail(error));

            if (string.Equals(oldChequeNo, correctChequeNo, StringComparison.Ordinal))
                return Ok(Fail("Correct Cheque No is the same as Old Cheque No. Nothing to change."));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().CorrectChequeNoPiv(asdNo, pivNo, oldChequeNo, correctChequeNo, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "CorrectChequeNoPiv failed. asdNo={asdNo}, pivNo={pivNo}, old={old}, new={new}, epfNo={epfNo}",
                    request.AsdNo, request.PivNo, request.OldChequeNo, request.CorrectChequeNo, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "The cheque number could not be corrected. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        // POST /api/asdfix/cancelpiv  (ASD Error Fix SMC: Cancel PIV)
        // Body: { "asdNo": "123", "referenceNo": "...", "epfNo": "012345" }
        [HttpPost]
        [Route("cancelpiv")]
        public IHttpActionResult CancelPiv([FromBody] CancelPivRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.ReferenceNo, "Reference No", out string referenceNo, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().CancelPiv(asdNo, referenceNo, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "CancelPiv failed. asdNo={asdNo}, refNo={refNo}, epfNo={epfNo}",
                    request.AsdNo, request.ReferenceNo, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "The PIV could not be cancelled. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        // POST /api/asdfix/canceldeletedpiv  (ASD Error Fix SMC: Cancel Deleted PIV)
        // Body: { "asdNo": "123", "referenceNo": "...", "epfNo": "012345" }
        [HttpPost]
        [Route("canceldeletedpiv")]
        public IHttpActionResult CancelDeletedPiv([FromBody] CancelDeletedPivRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.ReferenceNo, "Reference No", out string referenceNo, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().CancelDeletedPiv(asdNo, referenceNo, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "CancelDeletedPiv failed. asdNo={asdNo}, refNo={refNo}, epfNo={epfNo}",
                    request.AsdNo, request.ReferenceNo, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "The deleted PIV could not be restored. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        // POST /api/asdfix/cancelrefundrequestpiv  (ASD Error Fix SMC: Cancel Refund Request PIV)
        // Body: { "asdNo": "123", "pivNo": "...", "epfNo": "012345" }
        [HttpPost]
        [Route("cancelrefundrequestpiv")]
        public IHttpActionResult CancelRefundRequestPiv([FromBody] CancelRefundRequestPivRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.PivNo, "PIV No", out string pivNo, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().CancelRefundRequestPiv(asdNo, pivNo, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "CancelRefundRequestPiv failed. asdNo={asdNo}, pivNo={pivNo}, epfNo={epfNo}",
                    request.AsdNo, request.PivNo, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "The refund request could not be cancelled. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        // POST /api/asdfix/estimatestatuschange  (ASD Error Fix - SMC: Estimate Status Change)
        // Body: { "asdNo": "123", "status": "...", "estimateNo": "...", "epfNo": "012345" }
        [HttpPost]
        [Route("estimatestatuschange")]
        public IHttpActionResult EstimateStatusChange([FromBody] EstimateStatusChangeRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.Status, "Status", out string status, out error)
                || !TryRequireCode(request.EstimateNo, "Estimate No", out string estimateNo, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().EstimateStatusChange(asdNo, status, estimateNo, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "EstimateStatusChange failed. asdNo={asdNo}, estimateNo={estimateNo}, status={status}, epfNo={epfNo}",
                    request.AsdNo, request.EstimateNo, request.Status, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "The estimate status could not be changed. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        // POST /api/asdfix/jobstatuschange  (ASD Error Fix - SMC: Job Status Change)
        // Body: { "asdNo": "123", "projectNo": "...", "epfNo": "012345" }
        [HttpPost]
        [Route("jobstatuschange")]
        public IHttpActionResult JobStatusChange([FromBody] JobStatusChangeRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.ProjectNo, "Project No", out string projectNo, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().JobStatusChange(asdNo, projectNo, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "JobStatusChange failed. asdNo={asdNo}, projectNo={projectNo}, epfNo={epfNo}",
                    request.AsdNo, request.ProjectNo, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "The job status could not be changed. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        // POST /api/asdfix/updateuserlevel  (ASD Error Fix - SMC: Update User Level)
        // Body: { "asdNo": "123", "userId": "...", "level": "...", "epfNo": "012345" }
        [HttpPost]
        [Route("updateuserlevel")]
        public IHttpActionResult UpdateUserLevel([FromBody] UpdateUserLevelRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.UserId, "User ID", out string accountUserId, out error)
                || !TryRequireCode(request.Level, "Level", out string level, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().UpdateUserLevel(asdNo, accountUserId, level, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "UpdateUserLevel failed. asdNo={asdNo}, userId={userId}, level={level}, epfNo={epfNo}",
                    request.AsdNo, request.UserId, request.Level, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "The user level could not be updated. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        // POST /api/asdfix/deletejobno  (ASD Error Fix - SMC: Delete Job No)
        // Body: { "asdNo": "123", "estimateNo": "...", "epfNo": "012345" }
        [HttpPost]
        [Route("deletejobno")]
        public IHttpActionResult DeleteJobNo([FromBody] DeleteJobNoRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.EstimateNo, "Estimate No", out string estimateNo, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().DeleteJobNo(asdNo, estimateNo, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "DeleteJobNo failed. asdNo={asdNo}, estimateNo={estimateNo}, epfNo={epfNo}",
                    request.AsdNo, request.EstimateNo, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "The job no. could not be deleted. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        // POST /api/asdfix/updatecategorycode  (ASD Error Fix - SMC: Update Category Code)
        // Body: { "asdNo": "123", "categoryCode": "...", "estimateNo": "...", "epfNo": "012345" }
        [HttpPost]
        [Route("updatecategorycode")]
        public IHttpActionResult UpdateCategoryCode([FromBody] UpdateCategoryCodeRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.CategoryCode, "Category Code", out string categoryCode, out error)
                || !TryRequireCode(request.EstimateNo, "Estimate No", out string estimateNo, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().UpdateCategoryCode(asdNo, categoryCode, estimateNo, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "UpdateCategoryCode failed. asdNo={asdNo}, estimateNo={estimateNo}, categoryCode={categoryCode}, epfNo={epfNo}",
                    request.AsdNo, request.EstimateNo, request.CategoryCode, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "The category code could not be updated. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        // POST /api/asdfix/pcestdmtreturnedzero  (ASD Error Fix - MITFIN: Update PCESTDMT returned qty/cost to 0)
        // Body: { "asdNo": "123", "materialCode": "...", "estimateNo": "...", "epfNo": "012345" }
        [HttpPost]
        [Route("pcestdmtreturnedzero")]
        public IHttpActionResult PcestdmtReturnedZero([FromBody] PcestdmtReturnedZeroRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.MaterialCode, "Material Code", out string materialCode, out error)
                || !TryRequireCode(request.EstimateNo, "Estimate No", out string estimateNo, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().PcestdmtReturnedZero(asdNo, materialCode, estimateNo, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "PcestdmtReturnedZero failed. asdNo={asdNo}, estimateNo={estimateNo}, materialCode={materialCode}, epfNo={epfNo}",
                    request.AsdNo, request.EstimateNo, request.MaterialCode, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "PCESTDMT could not be updated. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        // POST /api/asdfix/intrhmtinpodmtstatus  (ASD Error Fix - MITFIN: Update INTRHMT/INPODMT Status)
        // Body: { "asdNo": "123", "documentNo": "...", "epfNo": "012345" }
        [HttpPost]
        [Route("intrhmtinpodmtstatus")]
        public IHttpActionResult IntrhmtInpodmtStatus([FromBody] IntrhmtInpodmtStatusRequest request)
        {
            if (request == null)
                return Ok(Fail("Request body is required."));

            if (!TryParseAsdNo(request.AsdNo, out int asdNo, out string error))
                return Ok(Fail(error));

            if (!TryRequireCode(request.DocumentNo, "Document No", out string documentNo, out error))
                return Ok(Fail(error));

            if (!TryRequireEpf(request.EpfNo, out string epfNo, out error))
                return Ok(Fail(error));

            try
            {
                var result = new StatusChangeDAL().IntrhmtInpodmtStatus(asdNo, documentNo, epfNo);
                return Ok(new { data = result, errorMessage = (string)null });
            }
            catch (StatusChangeException ex)
            {
                return Ok(Fail(ex.Message));
            }
            catch (Exception ex)
            {
                logger.Error(ex, "IntrhmtInpodmtStatus failed. asdNo={asdNo}, documentNo={documentNo}, epfNo={epfNo}",
                    request.AsdNo, request.DocumentNo, request.EpfNo);
                return Ok(new
                {
                    data = (object)null,
                    errorMessage = "The INTRHMT/INPODMT status could not be updated. Nothing was saved.",
                    errorDetails = ex.Message
                });
            }
        }

        private static bool TryParseAsdNo(string value, out int asdNo, out string error)
        {
            error = null;
            if (int.TryParse(value?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out asdNo)
                && asdNo >= 1 && asdNo <= 999999)
                return true;
            error = "ASD No. must be a whole number from 1 to 999999.";
            return false;
        }

        private static bool TryParseStatus(string value, string fieldName, out int status, out string error)
        {
            error = null;
            if (int.TryParse(value?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out status)
                && status >= 0 && status <= 9)
                return true;
            error = $"{fieldName} must be a number from 0 to 9.";
            return false;
        }

        private static bool TryRequireCode(string value, string fieldName, out string code, out string error)
        {
            code = value?.Trim();
            error = null;
            if (string.IsNullOrEmpty(code))
                error = $"{fieldName} is required.";
            else if (code.Length > 30)
                error = $"{fieldName} is too long (30 characters at most).";
            return error == null;
        }

        private static bool TryRequireEpf(string value, out string epfNo, out string error)
        {
            epfNo = value?.Trim();
            error = null;
            if (string.IsNullOrEmpty(epfNo) || epfNo.Length > 6)
                error = "Your EPF number is missing. Sign in again and retry.";
            return error == null;
        }

        private static object Fail(string message) => new { data = (object)null, errorMessage = message };

        private static object ServerError(Exception ex) => new
        {
            data = (object)null,
            errorMessage = "The status could not be changed. Nothing was saved.",
            errorDetails = ex.Message
        };
    }
}
