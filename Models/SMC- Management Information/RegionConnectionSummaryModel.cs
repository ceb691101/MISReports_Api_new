namespace MISReports_Api.Models.Accounts
{
    public class RegionConnectionSummaryModel
    {
        public string CompId { get; set; }
        public string DeptProvince { get; set; }
        public string DeptArea { get; set; }
        public string DeptNm { get; set; }
        public string Phase { get; set; }
        public string ConnectionType { get; set; }
        public decimal? CommitedCost { get; set; }
        public string CctName { get; set; }
    }
}
