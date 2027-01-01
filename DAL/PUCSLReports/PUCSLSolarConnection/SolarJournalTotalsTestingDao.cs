using MISReports_Api.DAL.PUCSLReports;
using MISReports_Api.DBAccess;
using MISReports_Api.Models.PUCSLReports.PUCSLSolarConnection;
using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;

namespace MISReports_Api.DAL.PUCSLReports.PUCSLSolarConnection
{
    internal enum JournalScheme { Fixed, Variable }

    /// <summary>
    /// What one journal lookup covers. Each report DAO fills it in with its own rules:
    /// cycle, Net Type mapping, and any extra Ordinary netmtcons filter (post_date, bill_cycle).
    /// </summary>
    internal sealed class JournalFilter
    {
        public JournalScheme Scheme;
        public PUCSLReportCategory ReportCategory;
        public string TypeCode;
        public int Cycle;

        /// <summary>netmtcons.net_type values for the Ordinary query.</summary>
        public string[] OrdinaryNetTypes;

        /// <summary>Extra Ordinary conditions starting with " AND ", alias n only, literals only.</summary>
        public string OrdinaryExtraCondition = "";

        /// <summary>customer.net_type values for the Bulk query; null skips Bulk.</summary>
        public string[] BulkNetTypes;
    }

    /// <summary>
    /// Journal totals of one tariff category. Credit and Debit are separate sums of the
    /// (always positive) journal amounts and are never netted. Units and EntriesWithoutRate
    /// cover the Credit journals only.
    /// </summary>
    internal sealed class JournalTotals
    {
        public decimal Credit;
        public decimal Debit;
        public decimal Units;
        public int EntriesWithoutRate;
    }

    /// <summary>
    /// Journal Amount / Journal Units for the PUCSL Testing reports (RepIdNo 244 and 257),
    /// using the SQL of the "Journals" reference document.
    ///
    /// Ordinary (InformixConnection): prn_dat_2 p, areas a, transac_types t, netmtcons n;
    /// transac_code IN ('JM','JT','JR'); n.acct_number = p.acct_number; n.calc_cycle = p.bill_cycle;
    /// n.net_type IN (...); Fixed (n.schm NOT IN ('3') OR n.schm IS NULL), Variable n.schm = '3'.
    ///
    /// Bulk (InformixBulkConnection): transac t, customer c, areas a, netmtcons n, netmeter p;
    /// txn_type IN ('EAJA','EPJA','ELJA'); t.added_blcy = n.bill_cycle = cycle; c.net_type IN (...);
    /// Fixed p.schm IN (1,2), Variable p.schm = 3.
    ///
    /// The document groups by crdt_code (Ordinary) and amt_stat (Bulk). Journal Amount keeps its
    /// existing meaning: the Credit journals (crdt_code 'C', amt_stat -1). Report 244 also shows the
    /// Debit journals (crdt_code 'D', amt_stat 1) as a separate total.
    /// The document's per-tariff queries are run once, grouped by tariff, and each tariff is mapped
    /// to its category (cus_cat 'O' Ordinary, 'B' Bulk); unmapped tariffs go to Unclassified.
    ///
    /// Journal Units: no units column exists in prn_dat_2 or transac, so units are the journal
    /// amount divided by netmtcons.rate of the same joined row (Ordinary rounded per journal to
    /// whole kWh, as before). Journals whose row has no rate are counted in EntriesWithoutRate.
    /// </summary>
    internal static class SolarJournalTotalsTestingDao
    {
        internal const string UnclassifiedTariff = SolarJournalsRetailFormat2Dao.UnclassifiedTariff;

        /// <summary>Credit journals only (Journal Amount / Units), as used by RepIdNo 257.</summary>
        public static Dictionary<string, (decimal Amount, decimal Units, int EntriesWithoutRate)> GetByTariffCategory(JournalFilter filter)
            => GetCreditDebitByTariffCategory(filter).ToDictionary(
                entry => entry.Key,
                entry => (entry.Value.Credit, entry.Value.Units, entry.Value.EntriesWithoutRate),
                StringComparer.OrdinalIgnoreCase);

        /// <summary>Separate Credit and Debit journal totals per tariff category (RepIdNo 244).</summary>
        public static Dictionary<string, JournalTotals> GetCreditDebitByTariffCategory(JournalFilter filter)
        {
            var totals = new Dictionary<string, JournalTotals>(StringComparer.OrdinalIgnoreCase);
            var db = new DBConnection();
            bool includeBulk = filter.BulkNetTypes != null && filter.BulkNetTypes.Length > 0;

            Dictionary<string, string> bulkCategories = null;
            using (var conn = db.GetConnection(false))
            {
                conn.Open();
                var ordinaryCategories = LoadTariffCategories(conn, "O");
                if (includeBulk) bulkCategories = LoadTariffCategories(conn, "B");
                ReadOrdinary(conn, filter, ordinaryCategories, totals);
            }

            if (includeBulk)
            {
                using (var conn = db.GetConnection(true))
                {
                    conn.Open();
                    ReadBulk(conn, filter, bulkCategories, totals);
                }
            }
            return totals;
        }

        private static void ReadOrdinary(OleDbConnection conn, JournalFilter f, Dictionary<string, string> categories,
            Dictionary<string, JournalTotals> totals)
        {
            var parameters = new List<object> { f.Cycle };
            string netTypes = InList(f.OrdinaryNetTypes, parameters);
            string schm = f.Scheme == JournalScheme.Variable ? "n.schm = '3'" : "(n.schm NOT IN ('3') OR n.schm IS NULL)";

            string location = "";
            if (f.ReportCategory == PUCSLReportCategory.Province)
            {
                location = " AND a.prov_code = ?";
                parameters.Add(f.TypeCode?.Trim());
            }
            else if (f.ReportCategory == PUCSLReportCategory.Region)
            {
                location = " AND a.region = ?";
                parameters.Add(f.TypeCode?.Trim());
            }

            string sql =
                "SELECT n.tariff_code, p.crdt_code, SUM(p.transac_amt), " +
                "SUM(CASE WHEN n.rate > 0 THEN ROUND(p.transac_amt / n.rate, 0) ELSE 0 END), " +
                "SUM(CASE WHEN (n.rate IS NULL OR n.rate <= 0) AND p.transac_amt <> 0 THEN 1 ELSE 0 END) " +
                "FROM prn_dat_2 p, areas a, transac_types t, netmtcons n " +
                "WHERE p.bill_cycle = ? AND p.transac_code IN ('JM','JT','JR') " +
                "AND n.acct_number = p.acct_number AND n.calc_cycle = p.bill_cycle " +
                "AND a.area_code = p.area_code AND t.transac_code = p.transac_code " +
                $"AND n.net_type IN ({netTypes}) AND {schm}" + location + f.OrdinaryExtraCondition +
                " GROUP BY 1, 2";

            Read(conn, sql, parameters, "C", "D", categories, totals);
        }

        private static void ReadBulk(OleDbConnection conn, JournalFilter f, Dictionary<string, string> categories,
            Dictionary<string, JournalTotals> totals)
        {
            var parameters = new List<object> { f.Cycle, f.Cycle };
            string schm = f.Scheme == JournalScheme.Variable ? "p.schm IN ('3')" : "p.schm IN ('1','2')";
            string netTypes = InList(f.BulkNetTypes, parameters);

            string location = "";
            if (f.ReportCategory == PUCSLReportCategory.Province)
            {
                // Bulk province codes are zero-padded ('01').
                string code = f.TypeCode?.Trim() ?? "";
                location = " AND a.prov_code = ?";
                parameters.Add(int.TryParse(code, out int number) ? number.ToString("D2") : code);
            }
            else if (f.ReportCategory == PUCSLReportCategory.Region)
            {
                location = " AND a.region = ?";
                parameters.Add(f.TypeCode?.Trim());
            }

            string sql =
                "SELECT n.tariff, t.amt_stat, SUM(t.txn_amt), " +
                "SUM(CASE WHEN n.rate > 0 THEN t.txn_amt / n.rate ELSE 0 END), " +
                "SUM(CASE WHEN (n.rate IS NULL OR n.rate <= 0) AND t.txn_amt <> 0 THEN 1 ELSE 0 END) " +
                "FROM transac t, customer c, areas a, netmtcons n, netmeter p " +
                "WHERE t.txn_type IN ('EAJA','EPJA','ELJA') AND t.added_blcy = ? AND c.acc_nbr = t.acc_nbr " +
                $"AND n.acc_nbr = t.acc_nbr AND n.bill_cycle = ? AND {schm} AND c.net_type IN ({netTypes}) " +
                "AND p.acc_nbr = n.acc_nbr AND t.acc_nbr = p.acc_nbr AND c.acc_nbr = p.acc_nbr " +
                "AND a.area_code = c.area_cd" + location +
                " GROUP BY 1, 2";

            Read(conn, sql, parameters, "-1", "1", categories, totals);
        }

        private static string InList(string[] values, List<object> parameters)
        {
            if (values == null || values.Length == 0) throw new ArgumentException("At least one net type is required.");
            parameters.AddRange(values);
            return string.Join(",", values.Select(_ => "?"));
        }

        /// <summary>Adds each row to Credit or Debit by its status column (crdt_code / amt_stat).</summary>
        private static void Read(OleDbConnection conn, string sql, List<object> parameters, string creditFlag, string debitFlag,
            Dictionary<string, string> categories, Dictionary<string, JournalTotals> totals)
        {
            using (var cmd = new OleDbCommand(sql, conn))
            {
                cmd.CommandTimeout = 300;
                foreach (var value in parameters) cmd.Parameters.AddWithValue("?", value);
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        string flag = Text(reader, 1);
                        if (flag != creditFlag && flag != debitFlag) continue;

                        string category = categories.TryGetValue(Text(reader, 0), out var mapped) ? mapped : UnclassifiedTariff;
                        if (!totals.TryGetValue(category, out var total)) totals[category] = total = new JournalTotals();

                        decimal amount = reader.IsDBNull(2) ? 0m : Convert.ToDecimal(reader.GetValue(2));
                        if (flag == debitFlag)
                        {
                            total.Debit += amount;
                            continue;
                        }
                        total.Credit += amount;
                        total.Units += reader.IsDBNull(3) ? 0m : Convert.ToDecimal(reader.GetValue(3));
                        total.EntriesWithoutRate += reader.IsDBNull(4) ? 0 : Convert.ToInt32(reader.GetValue(4));
                    }
                }
            }
        }

        private static Dictionary<string, string> LoadTariffCategories(OleDbConnection conn, string customerCategory)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            const string sql = "SELECT c.tariff_code, t.tariff_cat FROM cat_tariff_table c, tariff_category t " +
                               "WHERE c.tariff_cat = t.tariff_cat AND c.cus_cat = ?";
            using (var cmd = new OleDbCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("?", customerCategory);
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        string code = Text(reader, 0), category = Text(reader, 1);
                        if (code.Length > 0 && category.Length > 0) map[code] = category;
                    }
                }
            }
            return map;
        }

        private static string Text(OleDbDataReader reader, int index) =>
            reader.IsDBNull(index) ? "" : Convert.ToString(reader.GetValue(index), CultureInfo.InvariantCulture).Trim();
    }
}
