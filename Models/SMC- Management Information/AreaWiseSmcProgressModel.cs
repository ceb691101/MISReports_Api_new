using System;

namespace MISReports_Api.Models.SMC__Management_Information
{
    public class AreaWiseSmcProgressModel
    {
        public string DeptId { get; set; }
        public string ApplicationNo { get; set; }
        public string Name { get; set; }
        public DateTime? SubmitDate { get; set; }
        public DateTime? AppointmentDate { get; set; }
        public DateTime? EtimateDt { get; set; }
        public DateTime? ApprovedDate { get; set; }
        public DateTime? Piv2ConfirmedDate { get; set; }
        public DateTime? AllocatedDate { get; set; }
        public DateTime? FinishedDate { get; set; }
        public string ProjectNo { get; set; }
        public DateTime? PrjAssDt { get; set; }
        public DateTime? EngizedDate { get; set; }
        public string CompName { get; set; }
    }
}
