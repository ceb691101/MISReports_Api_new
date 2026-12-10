using MISReports_Api.DBAccess;
using MISReports_Api.Helpers;
using MISReports_Api.Models.PUCSLReports;
using MISReports_Api.Models.Shared;
using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Linq;

namespace MISReports_Api.DAL.PUCSLReports
{
    public class SolarJournalsRetailFormat2Dao
    {
        public BillCycleModel GetBillCycles()
        {
            var result = new BillCycleModel();
            using (var connection = new DBConnection().GetConnection(false))
            {
                connection.Open();
                int maxCycle;
                using (var command = new OleDbCommand("SELECT MAX(bill_cycle) FROM areas", connection))
                {
                    object value = command.ExecuteScalar();
                    if (value == null || value == DBNull.Value) throw new InvalidOperationException("No bill cycles are available.");
                    maxCycle = Convert.ToInt32(value);
                }
                int count;
                using (var command = new OleDbCommand("SELECT COUNT(*) FROM areas WHERE calc_cycle = ?", connection))
                {
                    command.Parameters.Add("calcCycle", OleDbType.Integer).Value = maxCycle;
                    count = Convert.ToInt32(command.ExecuteScalar());
                }
                if (count != 70) maxCycle--;
                if (maxCycle <= 0) throw new InvalidOperationException("No bill cycles are available.");
                result.MaxBillCycle = maxCycle.ToString();
                result.BillCycles = BillCycleHelper.Generate24MonthYearStrings(maxCycle);
            }
            return result;
        }

        public static void ValidateRequest(SolarJournalsRetailFormat2Request request)
        {
            if (request == null) throw new ArgumentException("Request body is required.");
            if (request.ReportCategory != "Province" && request.ReportCategory != "Division" && request.ReportCategory != "Entire CEB")
                throw new ArgumentException("Report category must be Province, Division, or Entire CEB.");
            if (request.ReportCategory != "Entire CEB" && string.IsNullOrWhiteSpace(request.LocationCode))
                throw new ArgumentException("Select a province or division.");
            if (request.SolarType != "NetAccounting" && request.SolarType != "NetPlus" && request.SolarType != "NetPlusPlus")
                throw new ArgumentException("Select a valid solar type.");
            int cycle;
            if (!int.TryParse(request.BillCycle, out cycle) || cycle <= 0)
                throw new ArgumentException("Select a valid bill cycle.");
        }

        internal const string UnclassifiedTariff = "Unclassified";

        public SolarJournalsRetailFormat2Response GetReport(SolarJournalsRetailFormat2Request request)
        {
            return GetReport(request, fixedSchemeOnly: false);
        }

        internal SolarJournalsRetailFormat2Response GetReport(SolarJournalsRetailFormat2Request request, bool fixedSchemeOnly)
        {
            ValidateRequest(request);
            int cycle = int.Parse(request.BillCycle);
            var period = GetYearMonth(cycle);
            var result = new SolarJournalsRetailFormat2Response { BillCycle = request.BillCycle };
            using (var connection = new DBConnection().GetConnection(false))
            {
                connection.Open();
                var rows = new Dictionary<string, SolarJournalsRetailFormat2Row>(StringComparer.OrdinalIgnoreCase);
                using (var command = new OleDbCommand("SELECT tariff_cat FROM tariff_category ORDER BY seq", connection))
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        string category = ReadText(reader, 0);
                        var row = new SolarJournalsRetailFormat2Row { TariffCategory = category, Year = period.year, Month = period.month };
                        rows.Add(category, row);
                        result.Rows.Add(row);
                    }
                }

                var credits = GetCredits(connection, request, cycle, fixedSchemeOnly);
                if (credits.Count == 0)
                    return result;

                var solarRows = GetBillingRows(connection, cycle, credits.Select(row => row.Account), solar: true, fixedSchemeOnly: fixedSchemeOnly)
                    .ToLookup(row => row.Account);
                var tariffs = GetRetailTariffs(connection, rows);
                var fallbackAccounts = credits
                    .Where(credit => FindTariff(solarRows, credit, tariffs, fixedSchemeOnly) == null)
                    .Select(credit => credit.Account);
                var billingRows = GetBillingRows(connection, cycle, fallbackAccounts, false)
                    .ToLookup(row => row.Account);

                foreach (var credit in credits)
                {
                    string category = FindTariff(solarRows, credit, tariffs, fixedSchemeOnly)
                        ?? FindTariff(billingRows, credit, tariffs, fixedSchemeOnly)
                        ?? UnclassifiedTariff;
                    if (!rows.TryGetValue(category, out var row))
                    {
                        row = new SolarJournalsRetailFormat2Row { TariffCategory = category, Year = period.year, Month = period.month };
                        rows.Add(category, row);
                        result.Rows.Add(row);
                    }

                    decimal amount = credit.Amount * credit.Count;
                    row.TransactionAmount = (row.TransactionAmount ?? 0m) + amount;
                    result.TotalTransactionAmount += amount;

                    var rates = GetAccountRows(solarRows, credit, fixedSchemeOnly)
                        .Where(item => MatchesRetailSolarType(item.NetType, request.SolarType))
                        .Select(item => item.Rate).Distinct().ToArray();
                    if (rates.Length == 1 && rates[0].GetValueOrDefault() > 0m)
                    {
                        // Apply the original Retail rounding rule to each journal before summing.
                        decimal units = Math.Round(credit.Amount / rates[0].Value, 0, MidpointRounding.AwayFromZero) * credit.Count;
                        row.Units = (row.Units ?? 0m) + units;
                        result.TotalUnits += units;
                    }
                    else if (credit.Amount != 0m)
                    {
                        row.EntriesWithoutRate += credit.Count;
                    }
                }
            }
            return result;
        }

        private static List<RetailCredit> GetCredits(OleDbConnection connection, SolarJournalsRetailFormat2Request request,
            int cycle, bool fixedSchemeOnly)
        {
            string locationFilter = request.ReportCategory == "Province"
                ? " AND a.prov_code = ?"
                : request.ReportCategory == "Division" ? " AND a.region = ?" : string.Empty;
            const string sql = @"
                SELECT p.acct_number, p.area_code, p.transac_amt, COUNT(*)
                FROM prn_dat_2 p, areas a
                WHERE p.bill_cycle = ? AND p.transac_code = ? AND p.crdt_code = 'C'
                  AND a.area_code = p.area_code
                  AND EXISTS (SELECT 1 FROM transac_types t WHERE t.transac_code = p.transac_code)";
            // Preserve journals with no matching solar record, while excluding known variable schemes.
            const string matchingSolarRow = @"SELECT 1 FROM netmtcons n WHERE n.acct_number = p.acct_number
                AND n.area_code = p.area_code AND n.calc_cycle = p.bill_cycle";
            string schemeFilter = fixedSchemeOnly ? $@"
                  AND (NOT EXISTS ({matchingSolarRow})
                       OR EXISTS ({matchingSolarRow} AND (n.schm NOT IN ('3') OR n.schm IS NULL)))" : string.Empty;
            var credits = new List<RetailCredit>();
            using (var command = new OleDbCommand(sql + locationFilter + schemeFilter + " GROUP BY 1, 2, 3", connection))
            {
                command.CommandTimeout = 300;
                command.Parameters.Add("billCycle", OleDbType.Integer).Value = cycle;
                string transactionCode = request.SolarType == "NetAccounting" ? "JM" : request.SolarType == "NetPlus" ? "JR" : "JT";
                command.Parameters.Add("transactionCode", OleDbType.VarChar).Value = transactionCode;
                if (request.ReportCategory != "Entire CEB")
                    command.Parameters.Add("locationCode", OleDbType.VarChar).Value = request.LocationCode.Trim();

                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        credits.Add(new RetailCredit
                        {
                            Account = ReadText(reader, 0),
                            Area = ReadText(reader, 1),
                            Amount = reader.IsDBNull(2) ? 0m : Convert.ToDecimal(reader.GetValue(2)),
                            Count = Convert.ToInt32(reader.GetValue(3))
                        });
                    }
                }
            }
            return credits;
        }

        private static List<BillingRow> GetBillingRows(OleDbConnection connection, int cycle, IEnumerable<string> accounts,
            bool solar, bool fixedSchemeOnly = false)
        {
            var rows = new List<BillingRow>();
            var keys = accounts.Where(account => account.Length > 0).Distinct().ToArray();
            const int batchSize = 200;
            string query = solar
                ? "SELECT n.acct_number, n.area_code, n.tariff_code, n.net_type, n.rate FROM netmtcons n WHERE n.calc_cycle = ?"
                : "SELECT acct_number, area_code, tariff_code FROM prn_dat_1 WHERE bill_cycle = ?";
            if (solar && fixedSchemeOnly)
                query += " AND (n.schm NOT IN ('3') OR n.schm IS NULL)";
            for (int i = 0; i < keys.Length; i += batchSize)
            {
                var batch = keys.Skip(i).Take(batchSize).ToArray();
                string markers = string.Join(",", batch.Select(key => "?"));
                using (var command = new OleDbCommand(query + $" AND acct_number IN ({markers})", connection))
                {
                    command.CommandTimeout = 300;
                    command.Parameters.Add("cycle", OleDbType.Integer).Value = cycle;
                    foreach (string account in batch)
                        command.Parameters.Add("account", OleDbType.VarChar).Value = account;

                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            rows.Add(new BillingRow
                            {
                                Account = ReadText(reader, 0),
                                Area = ReadText(reader, 1),
                                Tariff = ReadText(reader, 2),
                                NetType = solar ? ReadText(reader, 3) : "",
                                Rate = solar && !reader.IsDBNull(4) ? (decimal?)Convert.ToDecimal(reader.GetValue(4)) : null
                            });
                        }
                    }
                }
            }
            return rows;
        }

        private static Dictionary<string, string> GetRetailTariffs(OleDbConnection connection, Dictionary<string, SolarJournalsRetailFormat2Row> reportRows)
        {
            var tariffs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            const string sql = @"
                SELECT c.tariff_code, c.tariff_cat FROM cat_tariff_table c, tariff_category t
                WHERE c.tariff_cat = t.tariff_cat AND c.cus_cat = 'O'
                GROUP BY 1, 2";
            using (var command = new OleDbCommand(sql, connection))
            using (var reader = command.ExecuteReader())
                while (reader.Read())
                    tariffs.Add(ReadText(reader, 0), ReadText(reader, 1));

            using (var command = new OleDbCommand("SELECT tariff_code, tariff_class FROM tariff_code", connection))
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    string code = ReadText(reader, 0);
                    string tariffClass = ReadText(reader, 1);
                    string category = tariffClass == "D1" || tariffClass == "D1-TOU" ? "D"
                        : tariffClass == "R1" ? "R"
                        : tariffClass == "NET++" ? "N++"
                        : tariffClass;
                    if (!tariffs.ContainsKey(code) && reportRows.ContainsKey(category))
                        tariffs.Add(code, category);
                }
            }
            return tariffs;
        }

        private static string FindTariff(ILookup<string, BillingRow> lookup, RetailCredit credit,
            Dictionary<string, string> tariffs, bool requireMatchingArea)
        {
            var categories = GetAccountRows(lookup, credit, requireMatchingArea)
                .Select(row => tariffs.TryGetValue(row.Tariff, out var category) ? category : null)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            return categories.Length == 1 ? categories[0] : null;
        }

        private static IEnumerable<BillingRow> GetAccountRows(ILookup<string, BillingRow> lookup, RetailCredit credit,
            bool requireMatchingArea)
        {
            var candidates = lookup[credit.Account];
            var sameArea = candidates.Where(row => row.Area == credit.Area).ToArray();
            return requireMatchingArea || sameArea.Length > 0 ? sameArea : candidates;
        }

        private static bool MatchesRetailSolarType(string netType, string solarType)
        {
            switch (solarType)
            {
                case "NetAccounting": return netType == "2" || netType == "5";
                case "NetPlus": return netType == "3";
                default: return netType == "4";
            }
        }

        private static string ReadText(OleDbDataReader reader, int index) =>
            reader.IsDBNull(index) ? "" : reader.GetValue(index).ToString().Trim();

        private sealed class RetailCredit
        {
            public string Account;
            public string Area;
            public decimal Amount;
            public int Count;
        }

        private sealed class BillingRow
        {
            public string Account;
            public string Area;
            public string Tariff;
            public string NetType;
            public decimal? Rate;
        }

        private static (string year, string month) GetYearMonth(int cycle)
        {
            string monthYear = BillCycleHelper.ConvertToMonthYear(cycle);
            if (string.IsNullOrWhiteSpace(monthYear) || monthYear == "Unknown" || monthYear == "Invalid") return ("", "");
            string[] parts = monthYear.Split(' ');
            if (parts.Length != 2) return ("", "");
            return (parts[1], BillCycleHelper.ConvertMonthNameToNumber(parts[0]));
        }
    }
}
