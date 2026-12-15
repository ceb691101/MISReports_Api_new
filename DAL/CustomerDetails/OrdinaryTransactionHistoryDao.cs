using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using MISReports_Api.DBAccess;
using MISReports_Api.Helpers;
using MISReports_Api.Models.CustomerDetails;

namespace MISReports_Api.DAL.CustomerDetails
{
    internal sealed class OrdinaryTransactionHistoryDao
    {
        private const string CurrentBills = "prn_dat_1";
        private const string ArchivedBills = "prn_dat_1_his";

        public (IReadOnlyList<OrdinaryTransactionRow> Rows, OrdinaryTransactionCustomer Customer) GetHistory(
            string account, int fromCycle, int toCycle)
        {
            using (var connection = new DBConnection().GetConnection(false))
            {
                connection.Open();
                int cutoff = ReadCutoff(connection);
                string startingBillTable = fromCycle < cutoff ? ArchivedBills : CurrentBills;
                var customer = ReadCustomer(connection, startingBillTable, account, fromCycle);
                var entries = new List<LedgerEntry>();
                if (fromCycle < cutoff)
                    entries.AddRange(ReadBills(connection, ArchivedBills, account, fromCycle, Math.Min(toCycle, cutoff - 1)));
                if (toCycle >= cutoff)
                    entries.AddRange(ReadBills(connection, CurrentBills, account, Math.Max(fromCycle, cutoff), toCycle));

                var firstBill = entries.Where(entry => entry.Cycle == fromCycle)
                    .OrderBy(entry => entry.Date ?? DateTime.MaxValue).FirstOrDefault();
                entries.AddRange(ReadAdjustments(connection, account, fromCycle, toCycle));
                if (entries.Count == 0)
                    return (Array.Empty<OrdinaryTransactionRow>(), customer);

                decimal balance = firstBill?.PreviousBalance ?? ReadOpeningBalance(connection, account, fromCycle, cutoff);
                var rows = new List<OrdinaryTransactionRow>
                {
                    new OrdinaryTransactionRow
                    {
                        BillCycle = (fromCycle - 1).ToString(CultureInfo.InvariantCulture),
                        YrMnth = BillCycleHelper.ConvertToMonthYear(fromCycle - 1),
                        TransType = "B/F",
                        TransAmt = Math.Abs(balance),
                        Balance = Math.Abs(balance),
                        BalDrCr = Direction(balance)
                    }
                };

                foreach (var entry in entries.OrderBy(row => row.Cycle)
                    .ThenBy(row => row.Date ?? DateTime.MaxValue).ThenBy(row => row.IsBill))
                {
                    decimal previousBalance = balance;
                    balance += entry.Amount;
                    rows.Add(new OrdinaryTransactionRow
                    {
                        BillCycle = entry.Cycle.ToString(CultureInfo.InvariantCulture),
                        YrMnth = BillCycleHelper.ConvertToMonthYear(entry.Cycle),
                        Days = entry.Days,
                        Units = entry.Units,
                        MetRead1 = entry.Meter1,
                        MetRead2 = entry.Meter2,
                        MetRead3 = entry.Meter3,
                        TransDate = entry.Date?.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture) ?? "",
                        TransCode = entry.Code,
                        TransType = entry.Description,
                        TransAmt = Math.Abs(entry.Amount),
                        TransDrCr = Direction(entry.Amount),
                        PrvBalance = previousBalance,
                        Balance = Math.Abs(balance),
                        BalDrCr = Direction(balance)
                    });
                }
                return (rows, customer);
            }
        }

        private static OrdinaryTransactionCustomer ReadCustomer(OleDbConnection connection, string table, string account, int cycle)
        {
            string sql = $@"
                SELECT FIRST 1 p.cust_fname, p.cust_lname, p.address_1, p.address_2, p.address_3,
                       p.tariff_code, t.tariff_name, p.reader_code, p.dly_pack_no, p.walk_seq,
                       p.met_no1, p.met_no2, p.met_no3, a.area_name, v.prov_name, n.net_type
                FROM {table} p
                LEFT JOIN tariff_code t ON t.tariff_code = p.tariff_code
                LEFT JOIN areas a ON a.area_code = p.area_code
                LEFT JOIN provinces v ON v.prov_code = p.prov_code
                LEFT JOIN netmtcons n ON n.acct_number = p.acct_number AND n.bill_cycle = p.bill_cycle
                WHERE p.acct_number = ? AND p.bill_cycle = ?
                ORDER BY p.proc_date DESC,
                         CASE WHEN n.area_code = p.area_code THEN 0 ELSE 1 END, n.net_type";
            using (var command = new OleDbCommand(sql, connection))
            {
                command.Parameters.Add("account", OleDbType.VarChar, 10).Value = account;
                command.Parameters.Add("cycle", OleDbType.Integer).Value = cycle;
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read()) return null;
                    var name = string.Join(" ", new[] { ReadText(reader, 0), ReadText(reader, 1) }.Where(value => !string.IsNullOrEmpty(value)));
                    var address = string.Join(" ", new[] { ReadText(reader, 2), ReadText(reader, 3), ReadText(reader, 4) }.Where(value => !string.IsNullOrEmpty(value)));
                    var tariff = string.Join(" - ", new[] { ReadText(reader, 5), ReadText(reader, 6) }.Where(value => !string.IsNullOrEmpty(value)));
                    var walkSequence = ReadText(reader, 9);
                    if (walkSequence?.Length >= 5)
                        walkSequence = walkSequence.Substring(0, 3) + "." + walkSequence.Substring(3, 2);

                    var meter2 = ReadText(reader, 11);
                    var meter3 = ReadText(reader, 12);
                    return new OrdinaryTransactionCustomer
                    {
                        AcctNumber = account,
                        Name = name,
                        Address = address,
                        Tariff = tariff,
                        WlkOdr = ReadText(reader, 7) + ReadText(reader, 8) + walkSequence,
                        Met1 = ReadText(reader, 10),
                        Met2 = string.IsNullOrEmpty(meter2) ? "-" : meter2,
                        Met3 = string.IsNullOrEmpty(meter3) ? "-" : meter3,
                        AreaName = ReadText(reader, 13),
                        Province = ReadText(reader, 14),
                        NetType = FormatNetType(ReadText(reader, 15))
                    };
                }
            }
        }

        private static string FormatNetType(string code)
        {
            switch (code)
            {
                case "1": return "1 - Net Metering";
                case "2": return "2 - Net Accounting";
                case "3": return "3 - Net Plus";
                case "4": return "4 - Net Plus Plus";
                case "5": return "5 - Net Accounting (Converted from Net Metering)";
                case "":
                case null: return "-";
                default: return code;
            }
        }

        private static int ReadCutoff(OleDbConnection connection)
        {
            using (var command = new OleDbCommand("SELECT MAX(bill_cycle) FROM cuttoff_month", connection))
            {
                var value = command.ExecuteScalar();
                if (value == null || value == DBNull.Value || Convert.ToInt32(value) <= 0)
                    throw new DataException("No transaction history cutoff bill cycle is configured.");
                return Convert.ToInt32(value);
            }
        }

        private static List<LedgerEntry> ReadBills(OleDbConnection connection, string table, string account, int fromCycle, int toCycle)
        {
            string sql = $@"
                SELECT p.bill_cycle, p.duration, p.crnt_cons, p.proc_date, p.lst_bil_typ,
                       t.transac_desc, p.kwh_charge, p.prvs_balance, p.crnt_rd1, p.crnt_rd2, p.crnt_rd3
                FROM {table} p LEFT JOIN transac_types t ON p.lst_bil_typ = t.transac_code
                WHERE p.acct_number = ? AND p.bill_cycle BETWEEN ? AND ?
                ORDER BY p.bill_cycle, p.proc_date, p.lst_bil_typ";
            var bills = new List<LedgerEntry>();
            using (var command = CreateRangeCommand(connection, sql, account, fromCycle, toCycle))
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    var code = ReadText(reader, 4);
                    bills.Add(new LedgerEntry
                    {
                        Cycle = Convert.ToInt32(reader.GetValue(0)),
                        Days = ReadText(reader, 1),
                        Units = ReadText(reader, 2),
                        Date = reader.IsDBNull(3) ? (DateTime?)null : reader.GetDateTime(3),
                        Code = code,
                        Description = ReadText(reader, 5) ?? code,
                        Amount = ReadAmount(reader, 6),
                        PreviousBalance = ReadAmount(reader, 7),
                        Meter1 = ReadText(reader, 8),
                        Meter2 = ReadText(reader, 9),
                        Meter3 = ReadText(reader, 10),
                        IsBill = true
                    });
                }
            }
            return bills;
        }

        private static List<LedgerEntry> ReadAdjustments(OleDbConnection connection, string account, int fromCycle, int toCycle)
        {
            const string sql = @"
                SELECT p.bill_cycle, p.transac_date, p.transac_code, t.transac_desc, p.transac_amt, p.crdt_code
                FROM prn_dat_2 p LEFT JOIN transac_types t ON p.transac_code = t.transac_code
                WHERE p.acct_number = ? AND p.bill_cycle BETWEEN ? AND ?
                ORDER BY p.bill_cycle, p.transac_date, p.transac_code, p.transac_amt, p.crdt_code";
            var entries = new List<LedgerEntry>();
            using (var command = CreateRangeCommand(connection, sql, account, fromCycle, toCycle))
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    var code = ReadText(reader, 2);
                    decimal amount = ReadAmount(reader, 4);
                    entries.Add(new LedgerEntry
                    {
                        Cycle = Convert.ToInt32(reader.GetValue(0)),
                        Date = reader.IsDBNull(1) ? (DateTime?)null : reader.GetDateTime(1),
                        Code = code,
                        Description = ReadText(reader, 3) ?? code,
                        Amount = ReadText(reader, 5) == "C" ? -amount : amount
                    });
                }
            }
            return entries;
        }

        private static decimal ReadOpeningBalance(OleDbConnection connection, string account, int fromCycle, int cutoff)
        {
            // When the first cycle has no bill, carry the last bill's balance and any intervening entries forward.
            int previousCycle = fromCycle - 1;
            var previousBill = previousCycle >= cutoff
                ? ReadLastBill(connection, CurrentBills, account, cutoff, previousCycle)
                : null;
            if (previousBill == null)
                previousBill = ReadLastBill(connection, ArchivedBills, account, 1, Math.Min(previousCycle, cutoff - 1));

            int firstAdjustment = (previousBill?.Cycle ?? 0) + 1;
            decimal balance = previousBill?.Balance ?? 0m;
            if (firstAdjustment <= previousCycle)
                balance += ReadAdjustments(connection, account, firstAdjustment, previousCycle).Sum(entry => entry.Amount);
            return balance;
        }

        private static (int Cycle, decimal Balance)? ReadLastBill(
            OleDbConnection connection, string table, string account, int fromCycle, int toCycle)
        {
            string sql = $@"
                SELECT FIRST 1 bill_cycle, crnt_balance FROM {table}
                WHERE acct_number = ? AND bill_cycle BETWEEN ? AND ?
                ORDER BY bill_cycle DESC, proc_date DESC";
            using (var command = CreateRangeCommand(connection, sql, account, fromCycle, toCycle))
            using (var reader = command.ExecuteReader())
            {
                if (!reader.Read()) return null;
                return (Convert.ToInt32(reader.GetValue(0)), ReadAmount(reader, 1));
            }
        }

        private static OleDbCommand CreateRangeCommand(OleDbConnection connection, string sql, string account, int fromCycle, int toCycle)
        {
            var command = new OleDbCommand(sql, connection);
            command.Parameters.Add("account", OleDbType.VarChar, 10).Value = account;
            command.Parameters.Add("fromCycle", OleDbType.Integer).Value = fromCycle;
            command.Parameters.Add("toCycle", OleDbType.Integer).Value = toCycle;
            return command;
        }

        private static string ReadText(OleDbDataReader reader, int index) =>
            reader.IsDBNull(index) ? null : Convert.ToString(reader.GetValue(index), CultureInfo.InvariantCulture).Trim();

        private static decimal ReadAmount(OleDbDataReader reader, int index) =>
            reader.IsDBNull(index) ? 0m : Convert.ToDecimal(reader.GetValue(index), CultureInfo.InvariantCulture);

        private static string Direction(decimal amount) => amount > 0m ? "Dr" : amount < 0m ? "Cr" : "";

        private sealed class LedgerEntry
        {
            public int Cycle { get; set; }
            public DateTime? Date { get; set; }
            public string Code { get; set; }
            public string Description { get; set; }
            public decimal Amount { get; set; }
            public decimal PreviousBalance { get; set; }
            public string Days { get; set; } = "";
            public string Units { get; set; } = "";
            public string Meter1 { get; set; }
            public string Meter2 { get; set; }
            public string Meter3 { get; set; }
            public bool IsBill { get; set; }
        }
    }
}
