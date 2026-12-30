namespace MISReports_Api.Models.WorkInProgress
{
    public class WipSoftHardCloseCatCodeModel
    {
        public string CatCd { get; set; }
        public decimal HcJobsC { get; set; }
        public decimal HcJobs { get; set; }
        public decimal ScJobsC { get; set; }
        public decimal ScJobs { get; set; }
        public string CctName { get; set; }
    }
}
