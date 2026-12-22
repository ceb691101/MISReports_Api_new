using System;
using System.Globalization;
using System.IO;
using System.Text;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace MISReports_Api.Services.Reporting
{
    internal static class ReportExportTimestamp
    {
        private const double HeaderHeight = 20;

        private static string GetTimestamp()
        {
            var sriLankaTime = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330));
            return "Generated on: " + sriLankaTime.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture);
        }

        internal static byte[] AddToCsv(byte[] csv)
        {
            var timestamp = Encoding.UTF8.GetBytes("\"" + GetTimestamp() + "\"\r\n");
            var bomLength = csv.Length >= 3 && csv[0] == 0xef && csv[1] == 0xbb && csv[2] == 0xbf ? 3 : 0;
            var output = new byte[csv.Length + timestamp.Length];
            Buffer.BlockCopy(csv, 0, output, 0, bomLength);
            Buffer.BlockCopy(timestamp, 0, output, bomLength, timestamp.Length);
            Buffer.BlockCopy(csv, bomLength, output, bomLength + timestamp.Length, csv.Length - bomLength);
            return output;
        }

        internal static byte[] AddToPdf(byte[] pdf)
        {
            using (var input = new MemoryStream(pdf))
            using (var document = PdfReader.Open(input, PdfDocumentOpenMode.Modify))
            using (var output = new MemoryStream())
            {
                if (document.PageCount == 0)
                    return pdf;

                var page = document.Pages[0];
                var crop = page.EffectiveCropBoxReadOnly;
                var rotation = (page.Rotate % 360 + 360) % 360;
                page.MediaBox = ExpandTop(page.MediaBox, rotation);
                page.CropBox = ExpandTop(crop, rotation);

                var resources = page.Elements.GetDictionary("/Resources");
                if (resources == null)
                {
                    resources = new PdfDictionary(document);
                    page.Elements["/Resources"] = resources;
                }

                var fonts = resources.Elements.GetDictionary("/Font");
                if (fonts == null)
                {
                    fonts = new PdfDictionary(document);
                    resources.Elements["/Font"] = fonts;
                }

                var fontName = "/OneViewExportTimestamp";
                for (var suffix = 1; fonts.Elements.ContainsKey(fontName); suffix++)
                    fontName = "/OneViewExportTimestamp" + suffix.ToString(CultureInfo.InvariantCulture);

                var font = new PdfDictionary(document);
                font.Elements.SetName("/Type", "/Font");
                font.Elements.SetName("/Subtype", "/Type1");
                font.Elements.SetName("/BaseFont", "/Helvetica");
                document.Internals.AddObject(font);
                fonts.Elements[fontName] = font.Reference;

                var text = GetTimestamp().Replace(@"\", @"\\").Replace("(", @"\(").Replace(")", @"\)");
                var instructions = $"q\nBT\n{fontName} 8 Tf\n0.216 0.255 0.318 rg\n{TextMatrix(crop, rotation)} Tm\n({text}) Tj\nET\nQ\n";
                page.Contents.PrependContent().CreateStream(Encoding.ASCII.GetBytes(instructions));
                document.Save(output, false);
                return output.ToArray();
            }
        }

        // Extend the first page along its visual top edge without moving the original page content.
        private static PdfRectangle ExpandTop(PdfRectangle box, int rotation)
        {
            switch (rotation)
            {
                case 90:
                    return new PdfRectangle(new XPoint(box.X1 - HeaderHeight, box.Y1), new XPoint(box.X2, box.Y2));
                case 180:
                    return new PdfRectangle(new XPoint(box.X1, box.Y1 - HeaderHeight), new XPoint(box.X2, box.Y2));
                case 270:
                    return new PdfRectangle(new XPoint(box.X1, box.Y1), new XPoint(box.X2 + HeaderHeight, box.Y2));
                default:
                    return new PdfRectangle(new XPoint(box.X1, box.Y1), new XPoint(box.X2, box.Y2 + HeaderHeight));
            }
        }

        private static string TextMatrix(PdfRectangle box, int rotation)
        {
            switch (rotation)
            {
                case 90:
                    return FormattableString.Invariant($"0 1 -1 0 {box.X1 - 8:0.###} {box.Y1 + 14:0.###}");
                case 180:
                    return FormattableString.Invariant($"-1 0 0 -1 {box.X2 - 14:0.###} {box.Y1 - 8:0.###}");
                case 270:
                    return FormattableString.Invariant($"0 -1 1 0 {box.X2 + 8:0.###} {box.Y2 - 14:0.###}");
                default:
                    return FormattableString.Invariant($"1 0 0 1 {box.X1 + 14:0.###} {box.Y2 + 8:0.###}");
            }
        }
    }
}
