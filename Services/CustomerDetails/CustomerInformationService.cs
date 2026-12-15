using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MISReports_Api.DAL.CustomerDetails;
using MISReports_Api.DBAccess;
using MISReports_Api.Models.CustomerDetails;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MISReports_Api.Services.CustomerDetails
{
    internal sealed class CustomerInformationService
    {
        private static readonly Uri OrdinaryAccountValidationUrl =
            new Uri("http://pcds.ceb/PCDSServices/api/Payment/AccountNumberValidation");

        private static readonly Dictionary<string, string> BulkFormats = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["breakup-1"] = "bulkBreakup1",
            ["breakup-2"] = "bulkBreakup2",
            ["breakup-3"] = "bulkBreakup3",
            ["breakup-4"] = "bulkBreakup4",
            ["transaction-details-including-readings"] = "bulkBreakup5"
        };

        private static readonly HttpClient Client = new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        }) { Timeout = TimeSpan.FromSeconds(60) };

        private readonly Uri baseUri;

        public CustomerInformationService()
        {
            string configuredUrl = Environment.GetEnvironmentVariable("CEB_CUSTOMER_INFORMATION_API_URL");
            if (string.IsNullOrWhiteSpace(configuredUrl))
                configuredUrl = ConfigurationManager.AppSettings["CustomerInformationApiBaseUrl"];

            if (!Uri.TryCreate(configuredUrl?.Trim().TrimEnd('/') + "/", UriKind.Absolute, out baseUri) ||
                (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps) ||
                !string.IsNullOrEmpty(baseUri.UserInfo) || !string.IsNullOrEmpty(baseUri.Query) ||
                !string.IsNullOrEmpty(baseUri.Fragment))
            {
                throw new InvalidOperationException("Set CustomerInformationApiBaseUrl to the legacy billing API base URL.");
            }
        }

        public async Task<string> ValidateAccount(string account, CancellationToken cancellationToken)
        {
            if (account[2] == '7')
            {
                using (var connection = new DBConnection().GetConnection(true))
                using (var command = new OleDbCommand("SELECT FIRST 1 acc_nbr FROM customer WHERE acc_nbr = ?", connection))
                {
                    command.Parameters.Add("account", OleDbType.VarChar, 10).Value = account;
                    connection.Open();
                    return command.ExecuteScalar() == null ? null : "Bulk";
                }
            }

            var response = await GetPayload(OrdinaryAccountValidationUrl, new { account_no = account, userId = "1" }, cancellationToken);
            var validation = response?.GetValue("account_validation", StringComparison.OrdinalIgnoreCase) as JObject;
            var exists = validation?.GetValue("IS_Account_Exist", StringComparison.OrdinalIgnoreCase);
            if (!bool.TryParse(exists?.ToString(), out bool accountExists))
                throw new JsonSerializationException("Invalid Ordinary account validation response.");

            return accountExists ? "Ordinary" : null;
        }

        public static bool SupportsFormat(string customerType, string format)
        {
            // Existing detail-report callers omit the format and receive the full response.
            if (format == null) return true;
            return customerType == "Bulk" ? BulkFormats.ContainsKey(format)
                : format == "transaction-details" || format == "transaction-details-format-2" || format == "reading-history";
        }

        public async Task<IReadOnlyList<CustomerInformationMonth>> GetMonths(string account, string customerType,
            CancellationToken cancellationToken)
        {
            string endpoint = customerType == "Bulk" ? "billMonthBulk" : "billMonth";
            var rows = await GetRows(endpoint, new { acctNo = account }, "yrMnthDetail", cancellationToken);
            var months = new List<CustomerInformationMonth>();
            var seenCycles = new HashSet<int>();
            foreach (JObject row in rows.OfType<JObject>())
            {
                string label = row.GetValue("yrMonth", StringComparison.OrdinalIgnoreCase)?.ToString().Trim();
                var cycleText = Regex.Match(label ?? "", "^[0-9]+").Value;
                if (int.TryParse(cycleText, NumberStyles.None, CultureInfo.InvariantCulture, out int cycle) &&
                    cycle > 0 && seenCycles.Add(cycle))
                {
                    months.Add(new CustomerInformationMonth { BillCycle = cycle, Label = label });
                }
            }
            if (rows.Count > 0 && months.Count == 0)
                throw new JsonSerializationException("Invalid bill cycle rows returned by the legacy billing API.");

            return months;
        }

        public async Task<CustomerInformationReport> GetReport(string account, string customerType, int fromCycle,
            int toCycle, string format, CancellationToken cancellationToken)
        {
            var payload = new { acctNo = account, FbillCycle = fromCycle, TbillCycle = toCycle };
            if (customerType == "Bulk")
            {
                return new CustomerInformationReport
                {
                    CustomerType = customerType,
                    ReportFormat = format,
                    BulkTransactions = await GetRows(BulkFormats[format ?? "transaction-details-including-readings"],
                        payload, "customerTransDetail", cancellationToken)
                };
            }

            if (format == "transaction-details-format-2")
            {
                var transactions = await GetPayload(new Uri(baseUri, "OrdinaryCusTransactionF2"), payload, cancellationToken);
                return new CustomerInformationReport
                {
                    CustomerType = customerType,
                    ReportFormat = format,
                    OrdinaryCustomer = ReadCustomer(transactions),
                    OrdinaryTransactions = ReadRows(transactions, "customerTransDetail")
                };
            }

            var readings = await GetPayload(new Uri(baseUri, "OrdinaryReadingHistory"), payload, cancellationToken);
            var customer = ReadCustomer(readings);
            var readingRows = ReadRows(readings, "customerReadDetail");
            if (format == "reading-history")
            {
                return new CustomerInformationReport
                {
                    CustomerType = customerType,
                    ReportFormat = format,
                    OrdinaryReadings = readingRows,
                    OrdinaryCustomer = customer
                };
            }

            cancellationToken.ThrowIfCancellationRequested();
            var history = new OrdinaryTransactionHistoryDao().GetHistory(account, fromCycle, toCycle);
            return new CustomerInformationReport
            {
                CustomerType = customerType,
                ReportFormat = format,
                OrdinaryReadings = format == null ? readingRows : new JArray(),
                OrdinaryCustomer = history.Customer == null ? customer : JObject.FromObject(history.Customer),
                OrdinaryTransactions = JArray.FromObject(history.Rows)
            };
        }

        private async Task<JArray> GetRows(string endpoint, object payload, string field, CancellationToken cancellationToken)
        {
            return ReadRows(await GetPayload(new Uri(baseUri, endpoint), payload, cancellationToken), field);
        }

        private static async Task<JObject> GetPayload(Uri endpoint, object payload, CancellationToken cancellationToken)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Post, endpoint))
            {
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                request.Content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8, "application/json");
                using (var response = await Client.SendAsync(request, cancellationToken))
                {
                    response.EnsureSuccessStatusCode();
                    return JsonConvert.DeserializeObject<JObject>(await response.Content.ReadAsStringAsync(),
                        new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });
                }
            }
        }

        private static JArray ReadRows(JObject data, string field)
        {
            var value = data?.GetValue(field, StringComparison.OrdinalIgnoreCase);
            if (value is JArray rows && rows.All(row => row.Type == JTokenType.Object))
                return rows;
            if (value?.Type == JTokenType.Null)
                return new JArray();

            throw new JsonSerializationException($"Invalid {field} response from the legacy billing API.");
        }

        private static JObject ReadCustomer(JObject response) =>
            response?.GetValue("customerMasDetail", StringComparison.OrdinalIgnoreCase) as JObject;
    }
}
