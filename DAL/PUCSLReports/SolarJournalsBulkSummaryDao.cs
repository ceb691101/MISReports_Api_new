using MISReports_Api.DBAccess;
using MISReports_Api.Helpers;
using MISReports_Api.Models.PUCSLReports;
using System;
using System.Data.OleDb;

namespace MISReports_Api.DAL.PUCSLReports
{
    public class SolarJournalsBulkSummaryDao
    {
        public SolarJournalsRetailFormat2Response GetReport(SolarJournalsRetailFormat2Request request)
        {
            SolarJournalsRetailFormat2Dao.ValidateRequest(request);

            int cycle = int.Parse(request.BillCycle);
            string location = request.LocationCode?.Trim();
            string locationFilter = string.Empty;
            if (request.ReportCategory == "Province")
                locationFilter = " AND a.prov_code IN (?, ?)";
            else if (request.ReportCategory == "Division")
                locationFilter = " AND a.region = ?";

            // Resolve one unambiguous same-cycle rate per account before joining journals.
            string sql = @"
                SELECT c.tariff, SUM(t.txn_amt),
                       SUM(t.txn_amt / n.rate) AS units,
                       SUM(CASE WHEN n.rate IS NULL AND t.txn_amt <> 0 THEN 1 ELSE 0 END)
                FROM transac t
                JOIN customer c ON c.acc_nbr = t.acc_nbr
                JOIN areas a ON a.area_code = c.area_cd
                LEFT JOIN (
                    SELECT acc_nbr,
                           CASE WHEN MIN(rate) = MAX(rate) AND MIN(rate) > 0 AND COUNT(rate) = COUNT(*)
                                THEN MIN(rate) ELSE NULL END AS rate
                    FROM netmtcons WHERE bill_cycle = ? GROUP BY acc_nbr
                ) n ON n.acc_nbr = t.acc_nbr
                WHERE t.txn_type IN ('EAJA','EPJA','ELJA')
                  AND t.added_blcy = ?" + locationFilter + @"
                  AND t.amt_stat = -1
                  AND c.net_type = ?
                GROUP BY c.tariff
                ORDER BY 1, 2";

            var result = new SolarJournalsRetailFormat2Response { BillCycle = request.BillCycle };
            string[] period = BillCycleHelper.ConvertToMonthYear(cycle).Split(' ');
            string year = period.Length == 2 ? period[1] : "";
            string month = period.Length == 2 ? BillCycleHelper.ConvertMonthNameToNumber(period[0]) : "";

            using (var connection = new DBConnection().GetConnection(true))
            using (var command = new OleDbCommand(sql, connection))
            {
                command.CommandTimeout = 300;
                command.Parameters.Add("solarBillCycle", OleDbType.Integer).Value = cycle;
                command.Parameters.Add("addedBillCycle", OleDbType.Integer).Value = cycle;
                if (request.ReportCategory == "Province")
                {
                    int provinceNumber;
                    bool numericProvince = int.TryParse(location, out provinceNumber);
                    command.Parameters.Add("province", OleDbType.VarChar).Value = numericProvince ? provinceNumber.ToString("D2") : location;
                    command.Parameters.Add("provinceUnpadded", OleDbType.VarChar).Value = numericProvince ? provinceNumber.ToString() : location;
                }
                else if (request.ReportCategory == "Division")
                {
                    command.Parameters.Add("region", OleDbType.VarChar).Value = location;
                }
                string netType = request.SolarType == "NetAccounting" ? "2" : request.SolarType == "NetPlus" ? "3" : "4";
                command.Parameters.Add("netType", OleDbType.VarChar).Value = netType;

                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var row = new SolarJournalsRetailFormat2Row
                        {
                            TariffCategory = reader.IsDBNull(0) ? "" : reader.GetValue(0).ToString().Trim(),
                            Year = year,
                            Month = month,
                            TransactionAmount = reader.IsDBNull(1) ? (decimal?)null : Convert.ToDecimal(reader.GetValue(1)),
                            Units = reader.IsDBNull(2) ? (decimal?)null : Convert.ToDecimal(reader.GetValue(2)),
                            EntriesWithoutRate = Convert.ToInt32(reader.GetValue(3))
                        };
                        result.Rows.Add(row);
                        result.TotalTransactionAmount += row.TransactionAmount ?? 0m;
                        result.TotalUnits += row.Units ?? 0m;
                    }
                }
            }
            return result;
        }
    }
}
