using System;

namespace MISReports_Api.Models.WorkInProgress
{
    public class SoftCloseJobsProvinceWiseModel
    {
        public string ProjectNo { get; set; }
        public decimal? StdCost { get; set; }
        public string Descr { get; set; }
        public string FundId { get; set; }
        public string AccCode { get; set; }
        public string CatCd { get; set; }
        public string DeptId { get; set; }
        public string Area { get; set; }
        public DateTime? AprDt1 { get; set; }
        public string ResourceType { get; set; }
        public decimal? CommitedCost { get; set; }
        public string CctName { get; set; }
    }
}
