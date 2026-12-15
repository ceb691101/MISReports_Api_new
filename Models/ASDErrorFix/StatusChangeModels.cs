namespace MISReports_Api.Models
{
    /// <summary>Request body for POST /api/asdfix/statuschange.</summary>
    public class StatusChangeRequest
    {
        public string AsdNo { get; set; }
        public string TableName { get; set; }
        public string DocumentNo { get; set; }
        public string Status { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class StatusChangeResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousStatus { get; set; }
        public string TableName { get; set; }
        public string DocumentNo { get; set; }
        public int Status { get; set; }
        public int RowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/inwrhmtmstatus.</summary>
    public class InwrhmtmStatusRequest
    {
        public string AsdNo { get; set; }
        public string ChangeStatus { get; set; }
        public string MaterialCode { get; set; }
        public string CostCenter { get; set; }
        public string Warehouse { get; set; }
        public string GradeCode { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/fifowarehouse.</summary>
    public class FifoWarehouseRequest
    {
        public string AsdNo { get; set; }
        /// <summary>The new warehouse code to set on the document.</summary>
        public string Warehouse { get; set; }
        public string DocumentNo { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class FifoWarehouseResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousWarehouse { get; set; }
        public string Warehouse { get; set; }
        public string DocumentNo { get; set; }
        public int RowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/intrhmtrcfrom.</summary>
    public class IntrhmtRcFromRequest
    {
        public string AsdNo { get; set; }
        /// <summary>The new RC_FROM value (a whole number).</summary>
        public string RcFrom { get; set; }
        public string DocumentNo { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class IntrhmtRcFromResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousRcFrom { get; set; }
        public long RcFrom { get; set; }
        public string DocumentNo { get; set; }
        public int RowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/gltrnsitgen.</summary>
    public class GltrnsitGenRequest
    {
        public string AsdNo { get; set; }
        /// <summary>The new GEN value (GLTRNSIT.GEN is CHAR(1)).</summary>
        public string Gen { get; set; }
        public string DocumentNo { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class GltrnsitGenResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousGen { get; set; }
        public string Gen { get; set; }
        public string DocumentNo { get; set; }
        public int RowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/intrhmtexpsubac.</summary>
    public class IntrhmtExpSubAcRequest
    {
        public string AsdNo { get; set; }
        /// <summary>The new INTRHMT.EXP_CD value.</summary>
        public string ExpCode { get; set; }
        /// <summary>The new INTRHMT.SUB_AC value.</summary>
        public string SubAccount { get; set; }
        public string DocumentNo { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class IntrhmtExpSubAcResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousExpCode { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousSubAccount { get; set; }
        public string ExpCode { get; set; }
        public string SubAccount { get; set; }
        public string DocumentNo { get; set; }
        public int RowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/pctrxrevno.</summary>
    public class PctrxRevNoRequest
    {
        public string AsdNo { get; set; }
        /// <summary>PCTRXDTT or PCTRXDMT.</summary>
        public string TableName { get; set; }
        /// <summary>The new REV_NO value (NUMBER(20,0)).</summary>
        public string RevisionNo { get; set; }
        public string DocumentNo { get; set; }
        /// <summary>SEQ_NO of the row to change (NUMBER(4,0)).</summary>
        public string SequenceNo { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class PctrxRevNoResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousRevisionNo { get; set; }
        public string TableName { get; set; }
        /// <summary>Sent as text: up to 20 digits is more than a JavaScript number holds exactly.</summary>
        public string RevisionNo { get; set; }
        public string DocumentNo { get; set; }
        public int SequenceNo { get; set; }
        public int RowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/cancelreturnchequepiv (ASD Error Fix SMC).</summary>
    public class CancelReturnChequePivRequest
    {
        public string AsdNo { get; set; }
        public string PivNo { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class CancelReturnChequePivResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousDetailStatus { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousPaymentStatus { get; set; }
        public string PivNo { get; set; }
        /// <summary>PIV_DETAIL rows set to status 'Q'.</summary>
        public int DetailRowsUpdated { get; set; }
        /// <summary>PIV_PAYMENT rows whose status was cleared.</summary>
        public int PaymentRowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/correctchequenopiv (ASD Error Fix SMC).</summary>
    public class CorrectChequeNoPivRequest
    {
        public string AsdNo { get; set; }
        public string PivNo { get; set; }
        /// <summary>The cheque number currently on the PIV payment.</summary>
        public string OldChequeNo { get; set; }
        /// <summary>The cheque number to set.</summary>
        public string CorrectChequeNo { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class CorrectChequeNoPivResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        public string PivNo { get; set; }
        public string OldChequeNo { get; set; }
        public string CorrectChequeNo { get; set; }
        public int RowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/cancelpiv (ASD Error Fix SMC).</summary>
    public class CancelPivRequest
    {
        public string AsdNo { get; set; }
        /// <summary>PIV_DETAIL.REFERENCE_NO of the PIV(s) to cancel.</summary>
        public string ReferenceNo { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class CancelPivResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>PIV numbers that were changed.</summary>
        public string PivNos { get; set; }
        public string ReferenceNo { get; set; }
        public int RowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/canceldeletedpiv (ASD Error Fix SMC).</summary>
    public class CancelDeletedPivRequest
    {
        public string AsdNo { get; set; }
        /// <summary>PIV_DETAIL.REFERENCE_NO of the deleted PIV(s) to restore.</summary>
        public string ReferenceNo { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class CancelDeletedPivResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>PIV numbers that were changed.</summary>
        public string PivNos { get; set; }
        public string ReferenceNo { get; set; }
        public int RowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/cancelrefundrequestpiv (ASD Error Fix SMC).</summary>
    public class CancelRefundRequestPivRequest
    {
        public string AsdNo { get; set; }
        public string PivNo { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class CancelRefundRequestPivResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        public string PivNo { get; set; }
        /// <summary>PIV_DETAIL rows set from status 'FR' back to 'P'.</summary>
        public int DetailRowsUpdated { get; set; }
        /// <summary>PIV_REFUND rows deleted.</summary>
        public int RefundRowsDeleted { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/estimatestatuschange (ASD Error Fix - SMC).</summary>
    public class EstimateStatusChangeRequest
    {
        public string AsdNo { get; set; }
        public string Status { get; set; }
        public string EstimateNo { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class EstimateStatusChangeResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousPcesthttStatus { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousDashboardStatus { get; set; }
        public string EstimateNo { get; set; }
        public string Status { get; set; }
        /// <summary>DASHBOARD rows updated.</summary>
        public int DashboardRowsUpdated { get; set; }
        /// <summary>PCESTHTT rows updated.</summary>
        public int PcesthttRowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/jobstatuschange (ASD Error Fix - SMC).</summary>
    public class JobStatusChangeRequest
    {
        public string AsdNo { get; set; }
        public string ProjectNo { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class JobStatusChangeResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousPcesthmtStatus { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousDashboardStatus { get; set; }
        public string ProjectNo { get; set; }
        /// <summary>Status the job was set to (always 57).</summary>
        public int Status { get; set; }
        /// <summary>PCESTHMT rows updated.</summary>
        public int PcesthmtRowsUpdated { get; set; }
        /// <summary>DASHBOARD rows updated.</summary>
        public int DashboardRowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/updateuserlevel (ASD Error Fix - SMC).</summary>
    public class UpdateUserLevelRequest
    {
        public string AsdNo { get; set; }
        /// <summary>SAUSERM.USER_ID of the account to change.</summary>
        public string UserId { get; set; }
        public string Level { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class UpdateUserLevelResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousLevel { get; set; }
        /// <summary>SAUSERM.USER_ID of the account that was changed.</summary>
        public string AccountUserId { get; set; }
        public string Level { get; set; }
        public int RowsUpdated { get; set; }
        public string PfNo { get; set; }
        /// <summary>Role of the person who ran the fix (stored in ASD_FIX.USER_ID).</summary>
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/deletejobno (ASD Error Fix - SMC).</summary>
    public class DeleteJobNoRequest
    {
        public string AsdNo { get; set; }
        public string EstimateNo { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class DeleteJobNoResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>Project (job) no. of the deleted PCESTHMT row.</summary>
        public string DeletedJobNo { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousApplicationReferenceProjectNo { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousPcesthttStatus { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousPcesthttProjectNo { get; set; }
        public string EstimateNo { get; set; }
        /// <summary>PCESTHMT rows (status 22) deleted.</summary>
        public int PcesthmtRowsDeleted { get; set; }
        /// <summary>PCESTDMT rows deleted.</summary>
        public int PcestdmtRowsDeleted { get; set; }
        /// <summary>APPLICATION_REFERENCE rows whose PROJECTNO was cleared.</summary>
        public int ApplicationReferenceRowsUpdated { get; set; }
        /// <summary>PCESTHTT rows set to status 33 with PROJECT_NO cleared.</summary>
        public int PcesthttRowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/updatecategorycode (ASD Error Fix - SMC).</summary>
    public class UpdateCategoryCodeRequest
    {
        public string AsdNo { get; set; }
        public string CategoryCode { get; set; }
        public string EstimateNo { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class UpdateCategoryCodeResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousCategoryCode { get; set; }
        public string EstimateNo { get; set; }
        public string CategoryCode { get; set; }
        public int RowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/pcestdmtreturnedzero (ASD Error Fix - MITFIN).</summary>
    public class PcestdmtReturnedZeroRequest
    {
        public string AsdNo { get; set; }
        public string MaterialCode { get; set; }
        public string EstimateNo { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class PcestdmtReturnedZeroResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>RETURNED_QTY before the fix ("Not set" if it was NULL).</summary>
        public string PreviousReturnedQty { get; set; }
        /// <summary>RETURNED_COST before the fix ("Not set" if it was NULL).</summary>
        public string PreviousReturnedCost { get; set; }
        public string MaterialCode { get; set; }
        public string EstimateNo { get; set; }
        public int RowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    /// <summary>Request body for POST /api/asdfix/intrhmtinpodmtstatus (ASD Error Fix - MITFIN).</summary>
    public class IntrhmtInpodmtStatusRequest
    {
        public string AsdNo { get; set; }
        public string DocumentNo { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class IntrhmtInpodmtStatusResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>INTRHMT.STATUS before the fix ("Not set" if it was NULL).</summary>
        public string PreviousIntrhmtStatus { get; set; }
        /// <summary>INPODMT.STATUS before the fix ("No record" if the batch had no row).</summary>
        public string PreviousInpodmtStatus { get; set; }
        public string DocumentNo { get; set; }
        /// <summary>Status both tables were set to (always 1).</summary>
        public int Status { get; set; }
        public int IntrhmtRowsUpdated { get; set; }
        public int InpodmtRowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }

    public class InwrhmtmStatusResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        /// <summary>Value before the fix ("Not set" if it was NULL, "No record" if no row matched).</summary>
        public string PreviousStatus { get; set; }
        public string MaterialCode { get; set; }
        public string CostCenter { get; set; }
        public string Warehouse { get; set; }
        public string GradeCode { get; set; }
        public int ChangeStatus { get; set; }
        public int RowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }
}
