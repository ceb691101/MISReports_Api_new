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
        public string TableName { get; set; }
        public string DocumentNo { get; set; }
        public int Status { get; set; }
        public int RowsUpdated { get; set; }
        public string PfNo { get; set; }
        public string UserId { get; set; }
    }
}
