using MISReports_Api.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace MISReports_Api.Services.Reporting
{
    // Builds the bank slip upload file (.xlsx) for the Cost Center Wise Bank Slip report.
    // Written directly as Open XML (an .xlsx is a zip of XML parts) so no Excel library or licence is needed.
    //  - Columns A-L with fixed widths: 4, 3, 3, 12, 20, 2, 1, 12, 15, 15, 6, 6 characters
    //  - Every row 15 points high
    //  - Every cell stored as Text ("@") so leading zeros (000, 000000, account numbers) are kept
    public static class BankSlipXlsxWriter
    {
        private static readonly string[] Headers =
        {
            "Bank Code", "Branch Code", "", "Account No.", "Payee Name", "", "",
            "Amount", "Reference No 1", "Reference No 2", "Date", ""
        };

        // Column widths in characters, as shown in Excel's Column Width box
        private static readonly int[] ColumnWidths = { 4, 3, 3, 12, 20, 2, 1, 12, 15, 15, 6, 6 };

        private const double RowHeight = 15;

        public static byte[] Build(IList<CostCenterBankSlipModel> rows, bool includeHeader = true)
        {
            using (var ms = new MemoryStream())
            {
                using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
                {
                    AddEntry(zip, "[Content_Types].xml", ContentTypesXml);
                    AddEntry(zip, "_rels/.rels", RootRelsXml);
                    AddEntry(zip, "xl/workbook.xml", WorkbookXml);
                    AddEntry(zip, "xl/_rels/workbook.xml.rels", WorkbookRelsXml);
                    AddEntry(zip, "xl/styles.xml", StylesXml);
                    AddEntry(zip, "xl/worksheets/sheet1.xml", BuildSheetXml(rows ?? new List<CostCenterBankSlipModel>(), includeHeader));
                }
                return ms.ToArray();
            }
        }

        private static string BuildSheetXml(IList<CostCenterBankSlipModel> rows, bool includeHeader)
        {
            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
            // Excel ignores the row heights below unless the sheet has a sheetView
            sb.Append("<sheetViews><sheetView tabSelected=\"1\" workbookViewId=\"0\"/></sheetViews>");
            sb.Append("<sheetFormatPr defaultRowHeight=\"").Append(Num(RowHeight)).Append("\" customHeight=\"1\"/>");

            // Column widths (style 1 = Text, so anything typed later stays text too)
            sb.Append("<cols>");
            for (int i = 0; i < ColumnWidths.Length; i++)
            {
                sb.Append("<col min=\"").Append(i + 1).Append("\" max=\"").Append(i + 1)
                  .Append("\" width=\"").Append(Num(ToStoredWidth(ColumnWidths[i])))
                  .Append("\" style=\"1\" customWidth=\"1\"/>");
            }
            sb.Append("</cols>");

            sb.Append("<sheetData>");
            int rowNo = 1;
            if (includeHeader)
            {
                AppendRow(sb, rowNo++, Headers);
            }
            foreach (var r in rows)
            {
                AppendRow(sb, rowNo++, new[]
                {
                    r.BankCode, r.BranchCode, r.Constant1, r.AccountNo, r.PayeeName, r.Constant2,
                    r.Constant3, r.Amount, r.ReferenceNo1, r.ReferenceNo2, r.Date, r.Constant5
                });
            }
            sb.Append("</sheetData>");
            sb.Append("<pageMargins left=\"0.7\" right=\"0.7\" top=\"0.75\" bottom=\"0.75\" header=\"0.3\" footer=\"0.3\"/>");
            sb.Append("</worksheet>");
            return sb.ToString();
        }

        private static void AppendRow(StringBuilder sb, int rowNo, IList<string> values)
        {
            sb.Append("<row r=\"").Append(rowNo).Append("\" ht=\"").Append(Num(RowHeight)).Append("\" customHeight=\"1\">");
            for (int c = 0; c < values.Count; c++)
            {
                string v = values[c];
                if (string.IsNullOrEmpty(v)) continue;
                sb.Append("<c r=\"").Append(ColumnLetter(c)).Append(rowNo).Append("\" s=\"1\" t=\"inlineStr\"><is><t xml:space=\"preserve\">")
                  .Append(XmlEscape(v))
                  .Append("</t></is></c>");
            }
            sb.Append("</row>");
        }

        // Excel stores a little padding on top of the character count. This is the value Excel
        // itself writes for a width typed into the Column Width box; Excel rounds widths to whole
        // screen pixels, so it shows exactly the requested number on normal and high-DPI screens.
        private static double ToStoredWidth(int chars) => chars + 0.77734375;

        private static string ColumnLetter(int index) => ((char)('A' + index)).ToString();

        private static string Num(double value) =>
            value.ToString("0.########", System.Globalization.CultureInfo.InvariantCulture);

        private static string XmlEscape(string value)
        {
            var sb = new StringBuilder(value.Length);
            foreach (char ch in value)
            {
                switch (ch)
                {
                    case '&': sb.Append("&amp;"); break;
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '"': sb.Append("&quot;"); break;
                    default:
                        // Drop control characters that are not valid in XML
                        if (ch >= 0x20 || ch == '\t' || ch == '\n' || ch == '\r') sb.Append(ch);
                        break;
                }
            }
            return sb.ToString();
        }

        private static void AddEntry(ZipArchive zip, string name, string content)
        {
            var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
            {
                writer.Write(content);
            }
        }

        private const string ContentTypesXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
            "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
            "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
            "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
            "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
            "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
            "</Types>";

        private const string RootRelsXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
            "</Relationships>";

        private const string WorkbookXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
            "<bookViews><workbookView/></bookViews>" +
            "<sheets><sheet name=\"BankSlip\" sheetId=\"1\" r:id=\"rId1\"/></sheets>" +
            "</workbook>";

        private const string WorkbookRelsXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
            "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
            "</Relationships>";

        // Style 0 = General, style 1 = Text (built-in number format 49 "@")
        private const string StylesXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
            "<fonts count=\"1\"><font><sz val=\"11\"/><name val=\"Calibri\"/><family val=\"2\"/></font></fonts>" +
            "<fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills>" +
            "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
            "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
            "<cellXfs count=\"2\">" +
            "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
            "<xf numFmtId=\"49\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
            "</cellXfs>" +
            "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
            "</styleSheet>";
    }
}
