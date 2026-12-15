using MISReports_Api.DBAccess;
using MISReports_Api.Models.PUCSLReports;
using MISReports_Api.Models.PUCSLReports.PUCSLSolarConnection;
using System;
using System.Collections.Generic;
using System.Data.OleDb;

namespace MISReports_Api.DAL.PUCSLReports.PUCSLSolarConnection
{
    internal static class SolarJournalTotalsDao
    {
        internal const string UnclassifiedTariff = SolarJournalsRetailFormat2Dao.UnclassifiedTariff;

        public static Dictionary<string, (decimal Amount, decimal Units, int EntriesWithoutRate)> GetByTariffCategory(
            PUCSLRequest request, bool fixedSchemeOnly = false)
        {
            var journalsRequest = new SolarJournalsRetailFormat2Request
            {
                ReportCategory = request.ReportCategory == PUCSLReportCategory.Region ? "Division"
                    : request.ReportCategory == PUCSLReportCategory.EntireCEB ? "Entire CEB" : "Province",
                LocationCode = request.TypeCode,
                BillCycle = request.BillCycle,
                SolarType = request.SolarType.ToString()
            };

            var totals = new Dictionary<string, (decimal Amount, decimal Units, int EntriesWithoutRate)>(StringComparer.OrdinalIgnoreCase);
            var retail = new SolarJournalsRetailFormat2Dao().GetReport(journalsRequest, fixedSchemeOnly);
            foreach (var row in retail.Rows)
                Add(totals, row.TariffCategory, row);

            var bulk = new SolarJournalsBulkSummaryDao().GetReport(journalsRequest, fixedSchemeOnly);
            if (bulk.Rows.Count == 0)
                return totals;

            var bulkCategories = GetBulkTariffCategories();
            foreach (var row in bulk.Rows)
            {
                Add(totals, bulkCategories.TryGetValue(row.TariffCategory, out var category) ? category : UnclassifiedTariff, row);
            }
            return totals;
        }

        private static void Add(
            Dictionary<string, (decimal Amount, decimal Units, int EntriesWithoutRate)> totals,
            string category,
            SolarJournalsRetailFormat2Row row)
        {
            totals.TryGetValue(category, out var previous);
            totals[category] = (
                previous.Amount + (row.TransactionAmount ?? 0m),
                previous.Units + (row.Units ?? 0m),
                previous.EntriesWithoutRate + row.EntriesWithoutRate);
        }

        private static Dictionary<string, string> GetBulkTariffCategories()
        {
            const string sql = @"
                SELECT DISTINCT c.tariff_code, c.tariff_cat
                FROM cat_tariff_table c, tariff_category t
                WHERE c.tariff_cat = t.tariff_cat AND c.cus_cat = 'B'";
            var categories = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (var connection = new DBConnection().GetConnection(false))
            using (var command = new OleDbCommand(sql, connection))
            {
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                        categories.Add(reader.GetValue(0).ToString().Trim(), reader.GetValue(1).ToString().Trim());
                }
            }
            return categories;
        }
    }
}
