namespace MISReports_Api.Models
{
    public class WorkInProgressMaintenanceModel
    {
        public string AssignmentYear { get; set; }
        public string ProjectNo { get; set; }
        public string CategoryCode { get; set; }
        public string FundSource { get; set; }
        public int? WipYear { get; set; }
        public int? WipMonth { get; set; }
        public string Status { get; set; }
        public string ES { get; set; }
        public string ResourceType { get; set; }
        public decimal CommittedCost { get; set; }
        public string CctName { get; set; }
    }
}
