namespace MISReports_Api.Models
{
    /// <summary>Request body for POST /api/asdfix/inwrhmtmqtyonhand.</summary>
    public class UpdateQtyOnHandRequest
    {
        /// <summary>ASD No. (stored in ASD_FIX.ASD_NO).</summary>
        public string AsdNo { get; set; }
        /// <summary>INWRHMTM.MAT_CD</summary>
        public string MaterialCode { get; set; }
        /// <summary>INWRHMTM.DEPT_ID (shown as "CSC No." in the UI).</summary>
        public string DeptId { get; set; }
        /// <summary>INWRHMTM.GRADE_CD</summary>
        public string GradeCode { get; set; }
        /// <summary>INWRHMTM.WRH_CD</summary>
        public string WarehouseCode { get; set; }
        /// <summary>EPF number of the logged-in user (stored in ASD_FIX.PFNO).</summary>
        public string EpfNo { get; set; }
    }

    public class UpdateQtyOnHandResult
    {
        public int AsdFixId { get; set; }
        public int AsdNo { get; set; }
        public string MaterialCode { get; set; }
        public string DeptId { get; set; }
        public string GradeCode { get; set; }
        public string WarehouseCode { get; set; }
        /// <summary>QTY_ON_HAND before the update (null if it was NULL in the database).</summary>
        public decimal? PreviousQtyOnHand { get; set; }
        /// <summary>QTY_ALOCATD before the update (null if it was NULL in the database).</summary>
        public decimal? PreviousQtyAllocated { get; set; }
        public int QtyOnHand { get; set; }
        public int QtyAllocated { get; set; }
        public int RowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }
}
