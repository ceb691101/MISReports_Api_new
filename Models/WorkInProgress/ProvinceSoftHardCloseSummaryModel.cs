namespace MISReports_Api.Models
{
    public class ProvinceSoftHardCloseSummaryModel
    {
        public string DeptId { get; set; }
        public string CctName { get; set; }
        public int WipJobs { get; set; }
        public int SoftCloseJobs { get; set; }
        public int HardCloseJobs { get; set; }
        public string CompName { get; set; }
    }
}
