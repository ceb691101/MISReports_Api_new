using MISReports_Api.DBAccess;
using MISReports_Api.Helpers;
using MISReports_Api.Models.PUCSLReports.PUCSLSolarConnection;
using NLog;
using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;

namespace MISReports_Api.DAL.PUCSLReports.PUCSLSolarConnection
{
    /// <summary>
    /// PUCSL Testing report RepIdNo 257 - Solar Connection Summary (Different).
    ///
    /// Ordinary customers only (InformixConnection). Adapted from the original
    /// PUCSL Fixed / Variable "Entire CEB" ordinary queries, with:
    ///   n.calc_cycle = selected cycle
    ///   n.bill_cycle = selected cycle + 1
    ///   n.post_date  = 1st to 10th (whole day) of the month of the next bill cycle
    ///
    /// Solar Type -> net_type (same as the original PUCSL report, RepIdNo 58):
    ///   Net Accounting -> '2','5'   (combined into one row per tariff category)
    ///   Net Plus       -> '3'
    ///   Net Plus Plus  -> '4'
    ///   All            -> one separate group per Solar Type above
    ///
    /// Queries select tariff_code and net_type; each tariff_code is mapped to its
    /// tariff category with the ordinary (cus_cat='O') tariff lookup, and every
    /// tariff category is returned for every selected Solar Type, including zero rows.
    /// </summary>
    public class SolarConnectionSummaryDifferentDao
    {
        private readonly DBConnection _dbConnection = new DBConnection();
        private static readonly Logger logger = LogManager.GetCurrentClassLogger();

        private static readonly string[] TrackedRates = { "15.50", "22", "34.50", "37", "23.18", "27.06" };
        private const string TrackedRateList = "('15.50','22','34.50','37','23.18','27.06')";

        private static readonly SolarTypeGroup NetAccounting = new SolarTypeGroup("Net Accounting", "2", "5");
        private static readonly SolarTypeGroup NetPlus = new SolarTypeGroup("Net Plus", "3");
        private static readonly SolarTypeGroup NetPlusPlus = new SolarTypeGroup("Net Plus Plus", "4");

        // Variable capacity ranges, as in the original Variable report:
        // gen_cap > Min AND gen_cap <= Max, or gen_cap > Min when there is no Max.
        private static readonly CapacityRange[] VariableCapacityRanges =
        {
            new CapacityRange(0m, 20m, (model, customers, units, amount) =>
            {
                model.NoOfCustomers0To20 += customers;
                model.KwhUnits0To20 += units;
                model.PaidAmount0To20 += amount;
            }),
            new CapacityRange(20m, 100m, (model, customers, units, amount) =>
            {
                model.NoOfCustomers20To100 += customers;
                model.KwhUnits20To100 += units;
                model.PaidAmount20To100 += amount;
            }),
            new CapacityRange(100m, 500m, (model, customers, units, amount) =>
            {
                model.NoOfCustomers100To500 += customers;
                model.KwhUnits100To500 += units;
                model.PaidAmount100To500 += amount;
            }),
            new CapacityRange(500m, null, (model, customers, units, amount) =>
            {
                model.NoOfCustomersAbove500 += customers;
                model.KwhUnitsAbove500 += units;
                model.PaidAmountAbove500 += amount;
            }),
        };

        // ================================================================
        //  PUBLIC ENTRY POINTS
        // ================================================================

        public object GetReport(PUCSLRequest request)
        {
            if (request.SelectedReportType == PUCSLReportType.FixedSolarData)
                return GetFixedReport(request);
            if (request.SelectedReportType == PUCSLReportType.VariableSolarData)
                return GetVariableReport(request);

            throw new ArgumentException("Select Fixed Solar Data or Variable Solar Data for Solar Connection Summary (Different).");
        }

        public List<FixedSolarDataTestingModel> GetFixedReport(PUCSLRequest request)
        {
            var period = ReportPeriod.From(request);
            var groups = GetSolarTypeGroups(request.SolarType);
            logger.Info($"RepIdNo 257 Fixed: Category={request.ReportCategory}, TypeCode={request.TypeCode}, " +
                        $"CalcCycle={period.CalcCycle}, BillCycle={period.BillCycle}, SolarType={request.SolarType}");

            using (var conn = _dbConnection.GetConnection(false))
            {
                conn.Open();
                var lookup = TariffLookup.Load(conn);
                var rows = CreateRows(groups, lookup, period,
                    (group, category) => new FixedSolarDataTestingModel { NetType = group.Label, Category = category });

                // F1 - No of Customers (original: COUNT(acct_number) ... AND (schm NOT IN ('3') OR schm IS NULL))
                var count = new FixedQuery(request, period, groups, "COUNT(n.acct_number)", null);
                foreach (var r in ReadGrouped(conn, count, 1, lookup, rows))
                    r.Row.NoOfCustomers += Convert.ToInt32(r.Values[0]);

                // F2 - Sales and units at the tracked rates (original: rate, SUM(kwh_sales), SUM(unitsale) ... Rate IN (...) GROUP BY rate)
                var tracked = new FixedQuery(request, period, groups,
                    "n.rate, COALESCE(SUM(n.kwh_sales),0), COALESCE(SUM(n.unitsale),0)", "n.rate IN " + TrackedRateList, groupByRate: true);
                foreach (var r in ReadGrouped(conn, tracked, 3, lookup, rows))
                {
                    decimal units = Convert.ToDecimal(r.Values[2]);
                    switch (NormaliseRate(Convert.ToString(r.Values[0], CultureInfo.InvariantCulture)))
                    {
                        case "15.50": r.Row.KwhAt1550 += units; break;
                        case "22": r.Row.KwhAt22 += units; break;
                        case "34.50": r.Row.KwhAt3450 += units; break;
                        case "37": r.Row.KwhAt37 += units; break;
                        case "23.18": r.Row.KwhAt2318 += units; break;
                        case "27.06": r.Row.KwhAt2706 += units; break;
                    }
                    r.Row.PaidAmount += Convert.ToDecimal(r.Values[1]);
                }

                // F3 - Other rates (original: SUM(kwh_sales), SUM(unitsale) ... Rate NOT IN (...))
                var others = new FixedQuery(request, period, groups,
                    "COALESCE(SUM(n.kwh_sales),0), COALESCE(SUM(n.unitsale),0)", "n.rate NOT IN " + TrackedRateList);
                foreach (var r in ReadGrouped(conn, others, 2, lookup, rows))
                {
                    r.Row.KwhOthers += Convert.ToDecimal(r.Values[1]);
                    r.Row.PaidAmount += Convert.ToDecimal(r.Values[0]);
                }

                foreach (var row in rows.Ordered)
                {
                    row.OrdinaryNoOfCustomers = row.NoOfCustomers;
                    row.OrdinaryKwhAt1550 = row.KwhAt1550;
                    row.OrdinaryKwhAt22 = row.KwhAt22;
                    row.OrdinaryKwhAt3450 = row.KwhAt3450;
                    row.OrdinaryKwhAt37 = row.KwhAt37;
                    row.OrdinaryKwhAt2318 = row.KwhAt2318;
                    row.OrdinaryKwhAt2706 = row.KwhAt2706;
                    row.OrdinaryKwhOthers = row.KwhOthers;
                }

                ApplyJournals(request, period, groups, rows, JournalScheme.Fixed, (row, j) =>
                {
                    row.JournalAmount = j.Amount;
                    row.JournalUnits = j.Units;
                    row.JournalEntriesWithoutRate = j.EntriesWithoutRate;
                });

                logger.Info($"RepIdNo 257 Fixed: {rows.Ordered.Count} rows");
                return rows.Ordered;
            }
        }

        public List<VariableSolarDataTestingModel> GetVariableReport(PUCSLRequest request)
        {
            var period = ReportPeriod.From(request);
            var groups = GetSolarTypeGroups(request.SolarType);
            logger.Info($"RepIdNo 257 Variable: Category={request.ReportCategory}, TypeCode={request.TypeCode}, " +
                        $"CalcCycle={period.CalcCycle}, BillCycle={period.BillCycle}, SolarType={request.SolarType}");

            using (var conn = _dbConnection.GetConnection(false))
            {
                conn.Open();
                var lookup = TariffLookup.Load(conn);
                var rows = CreateRows(groups, lookup, period,
                    (group, category) => new VariableSolarDataTestingModel { NetType = group.Label, Category = category });

                // Original: SELECT count(*), SUM(unitsale), SUM(kwh_sales) FROM netmtcons n, areas a
                //           WHERE (gen_cap > 0 AND gen_cap <= 20) AND <net type> AND tariff_code=?
                //           AND n.calc_cycle=? AND schm='3' AND a.area_code=n.area_code
                foreach (var range in VariableCapacityRanges)
                {
                    var query = new VariableQuery(request, period, groups, range);
                    foreach (var r in ReadGrouped(conn, query, 3, lookup, rows))
                        range.Apply(r.Row, Convert.ToInt32(r.Values[0]), Convert.ToDecimal(r.Values[1]), Convert.ToDecimal(r.Values[2]));
                }

                ApplyJournals(request, period, groups, rows, JournalScheme.Variable, (row, j) =>
                {
                    row.JournalAmount = j.Amount;
                    row.JournalUnits = j.Units;
                    row.JournalEntriesWithoutRate = j.EntriesWithoutRate;
                });

                logger.Info($"RepIdNo 257 Variable: {rows.Ordered.Count} rows");
                return rows.Ordered;
            }
        }

        // ================================================================
        //  JOURNALS
        // ================================================================

        /// <summary>
        /// Journal Amount / Units (Journals document Ordinary SQL, joined on n.calc_cycle = p.bill_cycle)
        /// for the RepIdNo 257 population: calc_cycle C, bill_cycle C+1 and the 1st-10th post_date
        /// window, one lookup per Solar Type group so each keeps its RepIdNo 257 net types.
        /// Ordinary only, as is the rest of this report.
        /// </summary>
        private static void ApplyJournals<T>(PUCSLRequest request, ReportPeriod period, List<SolarTypeGroup> groups,
            ReportRows<T> rows, JournalScheme scheme, Action<T, (decimal Amount, decimal Units, int EntriesWithoutRate)> apply) where T : class
        {
            string extra = string.Format(CultureInfo.InvariantCulture, " AND n.bill_cycle = {0}", period.BillCycle) +
                           $" AND n.post_date >= DATETIME({period.PostDateFrom:yyyy-MM-dd} 00:00:00) YEAR TO SECOND" +
                           $" AND n.post_date < DATETIME({period.PostDateToExclusive:yyyy-MM-dd} 00:00:00) YEAR TO SECOND";

            foreach (var group in groups)
            {
                var totals = SolarJournalTotalsTestingDao.GetByTariffCategory(new JournalFilter
                {
                    Scheme = scheme,
                    ReportCategory = request.ReportCategory,
                    TypeCode = request.TypeCode,
                    Cycle = period.CalcCycle,
                    OrdinaryNetTypes = group.NetTypes,
                    OrdinaryExtraCondition = extra,
                    BulkNetTypes = null
                });
                foreach (var entry in totals)
                {
                    T row = rows.Find(group.NetTypes[0], entry.Key);
                    if (row != null) apply(row, entry.Value);
                }
            }
        }

        // ================================================================
        //  SOLAR TYPE GROUPS
        // ================================================================

        private static List<SolarTypeGroup> GetSolarTypeGroups(SolarNetType solarType)
        {
            switch (solarType)
            {
                case SolarNetType.NetAccounting: return new List<SolarTypeGroup> { NetAccounting };
                case SolarNetType.NetPlus: return new List<SolarTypeGroup> { NetPlus };
                case SolarNetType.NetPlusPlus: return new List<SolarTypeGroup> { NetPlusPlus };
                case SolarNetType.All: return new List<SolarTypeGroup> { NetAccounting, NetPlus, NetPlusPlus };
                default:
                    throw new ArgumentException("Select Net Accounting, Net Plus, Net Plus Plus or All for Solar Connection Summary (Different).");
            }
        }

        // ================================================================
        //  ROW BUILDING
        // ================================================================

        private static ReportRows<T> CreateRows<T>(List<SolarTypeGroup> groups, TariffLookup lookup, ReportPeriod period,
            Func<SolarTypeGroup, string, T> create) where T : class
        {
            var rows = new ReportRows<T>();
            foreach (var group in groups)
            {
                foreach (var category in lookup.Categories)
                {
                    T row = create(group, category);
                    SetPeriod(row, period);
                    rows.Add(group, category, row);
                }
            }
            return rows;
        }

        private static void SetPeriod(object row, ReportPeriod period)
        {
            if (row is FixedSolarDataTestingModel fixedRow)
            {
                fixedRow.Year = period.Year;
                fixedRow.Month = period.Month;
                fixedRow.BillCycle = period.BillCycle.ToString(CultureInfo.InvariantCulture);
            }
            else if (row is VariableSolarDataTestingModel variableRow)
            {
                variableRow.Year = period.Year;
                variableRow.Month = period.Month;
                variableRow.BillCycle = period.BillCycle.ToString(CultureInfo.InvariantCulture);
            }
        }

        /// <summary>
        /// Runs a query whose first two columns are tariff_code and net_type and returns,
        /// for each result row, the matching report row and the remaining column values.
        /// Rows whose tariff_code is not an ordinary tariff code, or whose net_type is
        /// outside the selected Solar Types, are skipped (as in the original per-category queries).
        /// </summary>
        private static IEnumerable<GroupedValues<T>> ReadGrouped<T>(OleDbConnection conn, ReportQuery query, int valueCount,
            TariffLookup lookup, ReportRows<T> rows) where T : class
        {
            var results = new List<GroupedValues<T>>();
            using (var cmd = new OleDbCommand(query.Sql, conn))
            {
                foreach (var value in query.Parameters) cmd.Parameters.AddWithValue("?", value);

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        string tariffCode = reader[0]?.ToString().Trim();
                        string netType = reader[1]?.ToString().Trim();
                        if (!lookup.TryGetCategory(tariffCode, out string category)) continue;

                        T row = rows.Find(netType, category);
                        if (row == null) continue;

                        var values = new object[valueCount];
                        for (int i = 0; i < valueCount; i++)
                        {
                            object raw = reader[i + 2];
                            values[i] = raw == null || raw == DBNull.Value ? (object)0m : raw;
                        }
                        results.Add(new GroupedValues<T> { Row = row, Values = values });
                    }
                }
            }
            return results;
        }

        private static string NormaliseRate(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return raw;
            if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value)) return raw.Trim();
            foreach (var rate in TrackedRates)
            {
                if (decimal.Parse(rate, CultureInfo.InvariantCulture) == value) return rate;
            }
            return raw.Trim();
        }

        // ================================================================
        //  QUERIES
        // ================================================================

        private abstract class ReportQuery
        {
            public string Sql { get; protected set; }
            public List<object> Parameters { get; } = new List<object>();

            /// <summary>
            /// Common RepIdNo 257 conditions, added in SQL order with matching parameters:
            /// net_type, calc_cycle, bill_cycle and the post_date window.
            /// </summary>
            protected string CommonConditions(ReportPeriod period, List<SolarTypeGroup> groups)
            {
                var netTypes = groups.SelectMany(g => g.NetTypes).ToList();
                foreach (var netType in netTypes) Parameters.Add(netType);
                Parameters.Add(period.CalcCycle.ToString(CultureInfo.InvariantCulture));
                Parameters.Add(period.BillCycle.ToString(CultureInfo.InvariantCulture));

                return $"n.net_type IN ({string.Join(",", netTypes.Select(_ => "?"))}) " +
                       "AND n.calc_cycle = ? AND n.bill_cycle = ? " +
                       $"AND n.post_date >= DATETIME({period.PostDateFrom:yyyy-MM-dd} 00:00:00) YEAR TO SECOND " +
                       $"AND n.post_date < DATETIME({period.PostDateToExclusive:yyyy-MM-dd} 00:00:00) YEAR TO SECOND";
            }

            /// <summary>Province / Division filters from the original queries.</summary>
            protected string LocationCondition(PUCSLRequest request, bool joinAreasForEntireCeb)
            {
                switch (request.ReportCategory)
                {
                    case PUCSLReportCategory.Province:
                        Parameters.Add(request.TypeCode);
                        return " AND a.area_code = n.area_code AND a.prov_code = ?";
                    case PUCSLReportCategory.Region:
                        Parameters.Add(request.TypeCode);
                        return " AND a.area_code = n.area_code AND a.region = ?";
                    default:
                        return joinAreasForEntireCeb ? " AND a.area_code = n.area_code" : "";
                }
            }

            protected static string FromClause(PUCSLRequest request, bool joinAreasForEntireCeb)
                => request.ReportCategory == PUCSLReportCategory.EntireCEB && !joinAreasForEntireCeb
                    ? "FROM netmtcons n"
                    : "FROM netmtcons n, areas a";
        }

        /// <summary>Fixed report: original Fixed ordinary conditions, (schm NOT IN ('3') OR schm IS NULL).</summary>
        private sealed class FixedQuery : ReportQuery
        {
            public FixedQuery(PUCSLRequest request, ReportPeriod period, List<SolarTypeGroup> groups,
                string selectColumns, string rateCondition, bool groupByRate = false)
            {
                // Original Fixed Entire CEB queries do not join areas.
                string where = CommonConditions(period, groups) +
                               " AND (n.schm NOT IN ('3') OR n.schm IS NULL)" +
                               (rateCondition == null ? "" : " AND " + rateCondition) +
                               LocationCondition(request, joinAreasForEntireCeb: false);
                Sql = $"SELECT n.tariff_code, n.net_type, {selectColumns} " +
                      $"{FromClause(request, joinAreasForEntireCeb: false)} WHERE {where} " +
                      "GROUP BY n.tariff_code, n.net_type" + (groupByRate ? ", n.rate" : "");
            }
        }

        /// <summary>Variable report: original Variable ordinary conditions, schm='3' and the gen_cap range.</summary>
        private sealed class VariableQuery : ReportQuery
        {
            public VariableQuery(PUCSLRequest request, ReportPeriod period, List<SolarTypeGroup> groups, CapacityRange range)
            {
                // Original Variable Entire CEB query joins areas (a.area_code = n.area_code).
                string where = range.Condition + " AND " + CommonConditions(period, groups) +
                               " AND n.schm = '3'" +
                               LocationCondition(request, joinAreasForEntireCeb: true);
                Sql = "SELECT n.tariff_code, n.net_type, COUNT(*), COALESCE(SUM(n.unitsale),0), COALESCE(SUM(n.kwh_sales),0) " +
                      $"{FromClause(request, joinAreasForEntireCeb: true)} WHERE {where} " +
                      "GROUP BY n.tariff_code, n.net_type";
            }
        }

        // ================================================================
        //  SUPPORTING TYPES
        // ================================================================

        private sealed class ReportPeriod
        {
            public int CalcCycle { get; private set; }
            public int BillCycle { get; private set; }
            public DateTime PostDateFrom { get; private set; }
            public DateTime PostDateToExclusive { get; private set; }
            public string Year { get; private set; }
            public string Month { get; private set; }

            public static ReportPeriod From(PUCSLRequest request)
            {
                if (!int.TryParse(request.CalcCycle, NumberStyles.Integer, CultureInfo.InvariantCulture, out int calcCycle) || calcCycle <= 1)
                    throw new ArgumentException("A valid calculation cycle is required.");

                int billCycle = calcCycle + 1;
                if (!string.IsNullOrWhiteSpace(request.BillCycle) &&
                    (!int.TryParse(request.BillCycle, NumberStyles.Integer, CultureInfo.InvariantCulture, out int sentBillCycle) || sentBillCycle != billCycle))
                    throw new ArgumentException("Bill cycle must be the calculation cycle + 1.");

                // Month of the next bill cycle, e.g. 457 -> "Sep 26".
                string label = BillCycleHelper.ConvertToMonthYear(billCycle);
                DateTime month = DateTime.ParseExact(label, "MMM yy", CultureInfo.InvariantCulture);
                var from = new DateTime(month.Year, month.Month, 1);

                return new ReportPeriod
                {
                    CalcCycle = calcCycle,
                    BillCycle = billCycle,
                    PostDateFrom = from,
                    PostDateToExclusive = from.AddDays(10), // up to and including the whole 10th
                    Year = month.ToString("yy", CultureInfo.InvariantCulture),
                    Month = month.Month.ToString(CultureInfo.InvariantCulture),
                };
            }
        }

        private sealed class SolarTypeGroup
        {
            public SolarTypeGroup(string label, params string[] netTypes)
            {
                Label = label;
                NetTypes = netTypes;
            }

            public string Label { get; }
            public string[] NetTypes { get; }
        }

        private sealed class CapacityRange
        {
            public CapacityRange(decimal minExclusive, decimal? maxInclusive,
                Action<VariableSolarDataTestingModel, int, decimal, decimal> apply)
            {
                Condition = maxInclusive.HasValue
                    ? string.Format(CultureInfo.InvariantCulture,
                        "(n.gen_cap > {0} AND n.gen_cap <= {1})", minExclusive, maxInclusive.Value)
                    : string.Format(CultureInfo.InvariantCulture, "(n.gen_cap > {0})", minExclusive);
                Apply = apply;
            }

            public string Condition { get; }
            public Action<VariableSolarDataTestingModel, int, decimal, decimal> Apply { get; }
        }

        private sealed class TariffLookup
        {
            private readonly Dictionary<string, string> _categoryByCode =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            public List<string> Categories { get; } = new List<string>();

            public bool TryGetCategory(string tariffCode, out string category)
            {
                category = null;
                return !string.IsNullOrEmpty(tariffCode) && _categoryByCode.TryGetValue(tariffCode, out category);
            }

            /// <summary>
            /// Original lookup: tariff_category ordered by seq, and the ordinary tariff codes
            /// of each category from cat_tariff_table (cus_cat = 'O').
            /// </summary>
            public static TariffLookup Load(OleDbConnection conn)
            {
                var lookup = new TariffLookup();
                using (var cmd = new OleDbCommand("SELECT tariff_cat FROM tariff_category ORDER BY seq", conn))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        string category = reader[0]?.ToString().Trim();
                        if (!string.IsNullOrEmpty(category)) lookup.Categories.Add(category);
                    }
                }

                const string codesSql =
                    "SELECT c.tariff_code, t.tariff_cat FROM cat_tariff_table c, tariff_category t " +
                    "WHERE c.tariff_cat = t.tariff_cat AND cus_cat = 'O'";
                using (var cmd = new OleDbCommand(codesSql, conn))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        string code = reader[0]?.ToString().Trim();
                        string category = reader[1]?.ToString().Trim();
                        if (!string.IsNullOrEmpty(code) && !string.IsNullOrEmpty(category))
                            lookup._categoryByCode[code] = category;
                    }
                }
                return lookup;
            }
        }

        private sealed class ReportRows<T> where T : class
        {
            private readonly Dictionary<string, T> _byKey = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<string, SolarTypeGroup> _groupByNetType = new Dictionary<string, SolarTypeGroup>();

            public List<T> Ordered { get; } = new List<T>();

            public void Add(SolarTypeGroup group, string category, T row)
            {
                foreach (var netType in group.NetTypes) _groupByNetType[netType] = group;
                _byKey[group.Label + "|" + category] = row;
                Ordered.Add(row);
            }

            /// <summary>Net types 2 and 5 both resolve to the single Net Accounting row.</summary>
            public T Find(string netType, string category)
            {
                if (netType == null || !_groupByNetType.TryGetValue(netType, out var group)) return null;
                return _byKey.TryGetValue(group.Label + "|" + category, out var row) ? row : null;
            }
        }

        private sealed class GroupedValues<T>
        {
            public T Row { get; set; }
            public object[] Values { get; set; }
        }
    }
}
