using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
namespace GenPower.Admin.Reporting;
/// <summary>Small standards-based .xlsx writer; exports the exact filtered ReportResult used on screen.</summary>
public static class ExcelReportExporter
{
    public static byte[] Export(ReportResult report)
    {
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        var data = new XElement(ns + "sheetData");
        var rowNumber = 0;
        void Row(params object[] values)
        {
            var row = new XElement(ns + "row", new XAttribute("r", ++rowNumber));
            for (var i = 0; i < values.Length; i++)
            {
                var cell = new XElement(ns + "c", new XAttribute("r", $"{(char)('A' + i)}{rowNumber}"));
                if (values[i] is decimal or int)
                    cell.Add(new XAttribute("s", "1"), new XElement(ns + "v", Convert.ToString(values[i], CultureInfo.InvariantCulture)));
                else
                    cell.Add(new XAttribute("t", "inlineStr"), new XElement(ns + "is", new XElement(ns + "t", values[i]?.ToString() ?? "")));
                row.Add(cell);
            }
            data.Add(row);
        }
        Row("GenPower generator report", report.Period, report.Currency);
        Row("Generator", "Invoiced", "Collected in month", "Outstanding on invoices", "Allocated A (current)", "Capacity A (current)");
        foreach (var r in report.Rows)
            Row(r.Generator, r.Billed, r.Collected, r.Outstanding, r.AllocatedAmps, r.CapacityAmps);
        Row("TOTAL", report.Billed, report.Collected, report.Outstanding);
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            void Add(string name, string xml)
            {
                var entry = zip.CreateEntry(name);
                using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                writer.Write(xml);
            }
            Add("[Content_Types].xml", """<?xml version="1.0" encoding="utf-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/></Types>""");
            Add("_rels/.rels", """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>""");
            Add("xl/workbook.xml", """<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="Generator report" sheetId="1" r:id="rId1"/></sheets></workbook>""");
            Add("xl/_rels/workbook.xml.rels", """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>""");
            Add("xl/styles.xml", """<styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><fonts count="1"><font><sz val="11"/><name val="Calibri"/></font></fonts><fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills><borders count="1"><border/></borders><cellStyleXfs count="1"><xf/></cellStyleXfs><cellXfs count="2"><xf xfId="0"/><xf xfId="0" numFmtId="2" applyNumberFormat="1"/></cellXfs></styleSheet>""");
            Add("xl/worksheets/sheet1.xml", new XElement(ns + "worksheet", new XElement(ns + "cols", new XElement(ns + "col", new XAttribute("min", 1), new XAttribute("max", 6), new XAttribute("width", 26), new XAttribute("customWidth", 1))), data).ToString());
        }
        return stream.ToArray();
    }
}
