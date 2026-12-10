using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace MISReports_Api.Models.CustomerDetails
{
    public class CustomerInformationRequest
    {
        public string AcctNo { get; set; }
        public int? FbillCycle { get; set; }
        public int? TbillCycle { get; set; }
        public string ReportFormat { get; set; }
    }

    internal class CustomerInformationMonth
    {
        [JsonProperty("billCycle")]
        public int BillCycle { get; set; }

        [JsonProperty("label")]
        public string Label { get; set; }
    }

    internal class CustomerInformationReport
    {
        [JsonProperty("customerType")]
        public string CustomerType { get; set; }

        [JsonProperty("reportFormat")]
        public string ReportFormat { get; set; }

        [JsonProperty("ordinaryReadings")]
        public JArray OrdinaryReadings { get; set; } = new JArray();

        [JsonProperty("ordinaryTransactions")]
        public JArray OrdinaryTransactions { get; set; } = new JArray();

        [JsonProperty("ordinaryCustomer")]
        public JObject OrdinaryCustomer { get; set; }

        [JsonProperty("bulkTransactions")]
        public JArray BulkTransactions { get; set; } = new JArray();
    }

    [JsonObject(NamingStrategyType = typeof(CamelCaseNamingStrategy))]
    internal class OrdinaryTransactionCustomer
    {
        public string AcctNumber { get; set; }
        public string Name { get; set; }
        public string Address { get; set; }
        public string Tariff { get; set; }
        public string AreaName { get; set; }
        public string Province { get; set; }
        public string WlkOdr { get; set; }
        public string Met1 { get; set; }
        public string Met2 { get; set; }
        public string Met3 { get; set; }
        public string NetType { get; set; }
    }

    [JsonObject(NamingStrategyType = typeof(CamelCaseNamingStrategy))]
    internal class OrdinaryTransactionRow
    {
        public string BillCycle { get; set; }
        public string YrMnth { get; set; }
        public string Days { get; set; } = "";
        public string Units { get; set; } = "";
        public string MetRead1 { get; set; }
        public string MetRead2 { get; set; }
        public string MetRead3 { get; set; }
        public string TransDate { get; set; } = "";
        public decimal TransAmt { get; set; }
        public string TransDrCr { get; set; } = "";
        public string TransCode { get; set; }
        public string TransType { get; set; }
        public decimal PrvBalance { get; set; }
        public decimal Balance { get; set; }
        public string BalDrCr { get; set; }
    }
}
