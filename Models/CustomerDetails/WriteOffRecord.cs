namespace MISReports_Api.Models.CustomerDetails
{
    public class WriteOffRecord
    {
        public string AccountNumber { get; set; }
        public string BillCycle { get; set; }
        public string Tariff { get; set; }
        public string CustomerName { get; set; }
        public string Address { get; set; }
        public decimal? CurrentBalance { get; set; }
        public string MeterNumbers { get; set; }
        public string LastReadingDate { get; set; }
        public string LastReadings { get; set; }
        public string WriteOffDate { get; set; }
    }
}
