using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.Text.RegularExpressions;
using MISReports_Api.DBAccess;
using MISReports_Api.Models.CustomerDetails;

namespace MISReports_Api.DAL.CustomerDetails
{
    internal sealed class WriteOffRecordsDao
    {
        public List<WriteOffRecord> GetRecords(string areaCode)
        {
            using (var connection = new DBConnection().GetConnection(false))
            {
                connection.Open();
                string source = GetProvinceDataSource(connection, areaCode);
                return source == null ? null : ReadRecords(connection, source, areaCode);
            }
        }

        private static string GetProvinceDataSource(OleDbConnection connection, string areaCode)
        {
            string source;
            using (var command = new OleDbCommand(@"
                SELECT p.prov_b_svr
                FROM areas a JOIN prov_servers p ON p.prov_code = a.prov_code
                WHERE a.area_code = ?", connection))
            {
                command.Parameters.AddWithValue("?", areaCode);
                source = Convert.ToString(command.ExecuteScalar()).Trim();
            }

            if (string.IsNullOrEmpty(source)) return null;

            // A bare server name or a POS mapping refers to that server's billing database.
            var parts = source.Split(new[] { '@' }, 2);
            if (parts.Length == 1 || parts[0].StartsWith("pos", StringComparison.OrdinalIgnoreCase))
                source = "billing@" + parts[parts.Length - 1].Trim();

            if (!Regex.IsMatch(source, @"\A[a-zA-Z0-9_]+@[a-zA-Z0-9_]+\z"))
                throw new InvalidOperationException("The area has an invalid province database mapping.");

            return source;
        }

        private static List<WriteOffRecord> ReadRecords(OleDbConnection connection, string source, string areaCode)
        {
            string sql = $@"
                SELECT a.acct_number, a.bill_cycle, b.tariff_name, a.cust_fname, a.cust_lname,
                       a.address_1, a.address_2, a.address_3, a.crnt_balance,
                       a.met_no_1, a.met_no_2, a.met_no_3, a.last_rd_dt,
                       a.last_rd_1, a.last_rd_2, a.last_rd_3, a.woff_date
                FROM {source}:writeoff a, {source}:tariff_code b
                WHERE a.area_code = ?
                  AND a.tariff_code = b.tariff_code
                ORDER BY a.woff_date DESC, a.acct_number, a.bill_cycle";

            var records = new List<WriteOffRecord>();
            using (var command = new OleDbCommand(sql, connection))
            {
                command.Parameters.AddWithValue("?", areaCode);
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        records.Add(new WriteOffRecord
                        {
                            AccountNumber = ReadText(reader, "acct_number"),
                            BillCycle = ReadText(reader, "bill_cycle"),
                            Tariff = ReadText(reader, "tariff_name"),
                            CustomerName = ReadText(reader, "cust_fname", "[Unreadable name field]") + ","
                                + ReadText(reader, "cust_lname", "[Unreadable name field]"),
                            Address = ReadText(reader, "address_1", "[Unreadable address field]") + ", "
                                + ReadText(reader, "address_2", "[Unreadable address field]") + ","
                                + ReadText(reader, "address_3", "[Unreadable address field]"),
                            CurrentBalance = reader["crnt_balance"] == DBNull.Value
                                ? (decimal?)null : Convert.ToDecimal(reader["crnt_balance"], CultureInfo.InvariantCulture),
                            MeterNumbers = string.Join(",", ReadText(reader, "met_no_1"), ReadText(reader, "met_no_2"), ReadText(reader, "met_no_3")),
                            LastReadingDate = "", // The supplied report layout leaves this field blank.
                            LastReadings = string.Join(",", ReadText(reader, "last_rd_1"), ReadText(reader, "last_rd_2"), ReadText(reader, "last_rd_3")),
                            WriteOffDate = reader["woff_date"] == DBNull.Value ? ""
                                : Convert.ToDateTime(reader["woff_date"], CultureInfo.InvariantCulture).ToString("dd-MM-yyyy", CultureInfo.InvariantCulture)
                        });
                    }
                }
            }

            return records;
        }

        private static string ReadText(OleDbDataReader reader, string column, string unreadableValue = null)
        {
            try
            {
                return Convert.ToString(reader[column], CultureInfo.InvariantCulture).Trim();
            }
            catch (InvalidCastException) when (unreadableValue != null)
            {
                // Keep the record when an Informix name or address field cannot be decoded.
                return unreadableValue;
            }
        }
    }
}
