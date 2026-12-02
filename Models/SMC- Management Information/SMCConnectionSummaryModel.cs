namespace MISReports_Api.Models.SMC__Management_Information
{
    public class SMCConnectionSummaryModel
    {
        public string DeptRegion { get; set; }
        public string DeptProvince { get; set; }
        public string DeptArea { get; set; }
        public string TariffCode { get; set; }
        public int NoOfApplications { get; set; }
        public int NoOfConnections { get; set; }
    }
}
