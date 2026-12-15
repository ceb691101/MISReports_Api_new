namespace MISReports_Api.Models.Commercial
{
    public class SPSStatusReportModel
    {
        public string ApplicationNo { get; set; }
        public string StreetAddress { get; set; }
        public string Suburb { get; set; }
        public string City { get; set; }
        public string FullName { get; set; }
        public string Description { get; set; }
        public string EntBy { get; set; }
        public string EntryDate { get; set; }
        public string PlanningBy { get; set; }
        public string PlanningDate { get; set; }
        public string ValidateBy { get; set; }
        public string ValidateDate { get; set; }
        public string TranStatus { get; set; }
        public string PostDeptId { get; set; }
        public string CctName { get; set; }
    }
}
