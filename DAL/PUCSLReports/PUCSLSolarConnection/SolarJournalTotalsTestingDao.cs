using MISReports_Api.DAL.PUCSLReports;
using MISReports_Api.Models.PUCSLReports;
using MISReports_Api.Models.PUCSLReports.PUCSLSolarConnection;
using System;
using System.Collections.Generic;

namespace MISReports_Api.DAL.PUCSLReports.PUCSLSolarConnection
{
    // Ordinary-only journal totals for the independent PUCSL Testing reports.
    internal static class SolarJournalTotalsTestingDao
    {
        internal const string UnclassifiedTariff = SolarJournalsRetailFormat2Dao.UnclassifiedTariff;

        public static Dictionary<string, (decimal Amount, decimal Units, int EntriesWithoutRate)> GetByTariffCategory(PUCSLRequest request)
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
            var retail = new SolarJournalsRetailFormat2Dao().GetReport(journalsRequest);
            foreach (var row in retail.Rows)
            {
                totals.TryGetValue(row.TariffCategory, out var previous);
                totals[row.TariffCategory] = (
                    previous.Amount + (row.TransactionAmount ?? 0m),
                    previous.Units + (row.Units ?? 0m),
                    previous.EntriesWithoutRate + row.EntriesWithoutRate);
            }
            return totals;
        }
    }
}
