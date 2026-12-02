namespace MISReports_Api.Models
{
    // One row per project (LAB / MAT / OTH already pivoted in SQL)
    public class AreaWorkInProgressModel
    {
        public string DeptId { get; set; }
        public string AssignmentYear { get; set; }
        public string ProjectNo { get; set; }
        public string CategoryCode { get; set; }
        public string FundSource { get; set; }
        public int WipYear { get; set; }
        public int WipMonth { get; set; }
        public string Status { get; set; }
        public decimal LabourCost { get; set; }
        public decimal MaterialCost { get; set; }
        public decimal OtherCost { get; set; }
        public decimal TotalCost { get; set; }
        public string AreaName { get; set; }
    }

    // Grand total row shown at the end of the report
    public class AreaWorkInProgressTotalsModel
    {
        public decimal LabourCost { get; set; }
        public decimal MaterialCost { get; set; }
        public decimal OtherCost { get; set; }
        public decimal TotalCost { get; set; }
    }
}
