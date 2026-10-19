using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace Gym.Api.Http;

internal static class TabularFile
{
    private static readonly XNamespace Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Relationships = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace OfficeRelationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace ContentTypes = "http://schemas.openxmlformats.org/package/2006/content-types";

    public static byte[] WriteXlsx(IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<string>> rows)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(zip, "[Content_Types].xml", ContentTypesXml());
            Write(zip, "_rels/.rels", RootRels());
            Write(zip, "xl/workbook.xml", WorkbookXml());
            Write(zip, "xl/_rels/workbook.xml.rels", WorkbookRels());
            Write(zip, "xl/worksheets/sheet1.xml", SheetXml(headers, rows));
        }

        return stream.ToArray();
    }

    public static IReadOnlyList<Dictionary<string, string>> Read(Stream stream, string fileName)
    {
        if (fileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) || !LooksLikeZip(stream))
            return ReadCsv(stream);
        return ReadXlsx(stream);
    }

    private static bool LooksLikeZip(Stream stream)
    {
        if (!stream.CanSeek)
            return false;
        var position = stream.Position;
        var first = stream.ReadByte();
        var second = stream.ReadByte();
        stream.Position = position;
        return first == 'P' && second == 'K';
    }

    private static IReadOnlyList<Dictionary<string, string>> ReadCsv(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var text = reader.ReadToEnd().TrimStart('\uFEFF');
        var table = ParseCsv(text);
        return ToDictionaries(table);
    }

    private static IReadOnlyList<Dictionary<string, string>> ReadXlsx(Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var sheet = zip.GetEntry("xl/worksheets/sheet1.xml") ?? throw new InvalidDataException("Excel 中没有工作表");
        using var sheetStream = sheet.Open();
        var document = XDocument.Load(sheetStream);
        var shared = ReadSharedStrings(zip);
        var table = new List<List<string>>();
        foreach (var row in document.Descendants(Spreadsheet + "row"))
        {
            var cells = row.Elements(Spreadsheet + "c").Select(cell => CellText(cell, shared)).ToList();
            table.Add(cells);
        }

        return ToDictionaries(table);
    }

    private static IReadOnlyList<string> ReadSharedStrings(ZipArchive zip)
    {
        var entry = zip.GetEntry("xl/sharedStrings.xml");
        if (entry is null)
            return Array.Empty<string>();
        using var stream = entry.Open();
        var document = XDocument.Load(stream);
        return document.Descendants(Spreadsheet + "si").Select(item => string.Concat(item.Descendants(Spreadsheet + "t").Select(node => node.Value))).ToList();
    }

    private static string CellText(XElement cell, IReadOnlyList<string> shared)
    {
        var type = cell.Attribute("t")?.Value;
        if (type == "inlineStr")
            return cell.Descendants(Spreadsheet + "t").FirstOrDefault()?.Value ?? "";
        var value = cell.Element(Spreadsheet + "v")?.Value ?? "";
        if (type == "s" && int.TryParse(value, out var index) && index >= 0 && index < shared.Count)
            return shared[index];
        return value;
    }

    private static IReadOnlyList<Dictionary<string, string>> ToDictionaries(IReadOnlyList<IReadOnlyList<string>> table)
    {
        if (table.Count == 0)
            return Array.Empty<Dictionary<string, string>>();
        var headers = table[0].Select(header => header.Trim()).ToList();
        var rows = new List<Dictionary<string, string>>();
        for (var i = 1; i < table.Count; i++)
        {
            if (table[i].All(string.IsNullOrWhiteSpace))
                continue;
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var column = 0; column < headers.Count && column < table[i].Count; column++)
                row[headers[column]] = table[i][column].Trim();
            rows.Add(row);
        }

        return rows;
    }

    internal static List<List<string>> ParseCsv(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (quoted)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        cell.Append('"');
                        i++;
                    }
                    else
                    {
                        quoted = false;
                    }
                }
                else
                {
                    cell.Append(ch);
                }

                continue;
            }

            if (ch == '"')
            {
                quoted = true;
                continue;
            }

            if (ch == ',')
            {
                row.Add(cell.ToString());
                cell.Clear();
                continue;
            }

            if (ch == '\n')
            {
                row.Add(cell.ToString().TrimEnd('\r'));
                cell.Clear();
                rows.Add(row);
                row = new List<string>();
                continue;
            }

            if (ch != '\r')
                cell.Append(ch);
        }

        if (cell.Length > 0 || row.Count > 0)
        {
            row.Add(cell.ToString());
            rows.Add(row);
        }

        return rows;
    }

    private static string SheetXml(IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var sheet = new XElement(Spreadsheet + "sheetData");
        sheet.Add(RowXml(1, headers));
        for (var i = 0; i < rows.Count; i++)
            sheet.Add(RowXml(i + 2, rows[i]));
        var worksheet = new XElement(Spreadsheet + "worksheet", sheet);
        return new XDocument(worksheet).ToString(SaveOptions.DisableFormatting);
    }

    private static XElement RowXml(int index, IReadOnlyList<string> values)
    {
        var row = new XElement(Spreadsheet + "row", new XAttribute("r", index));
        for (var i = 0; i < values.Count; i++)
        {
            var reference = ColumnName(i) + index.ToString(CultureInfo.InvariantCulture);
            row.Add(new XElement(Spreadsheet + "c",
                new XAttribute("r", reference),
                new XAttribute("t", "inlineStr"),
                new XElement(Spreadsheet + "is", new XElement(Spreadsheet + "t", values[i] ?? ""))));
        }

        return row;
    }

    private static string ColumnName(int index)
    {
        var name = "";
        var value = index;
        do
        {
            name = (char)('A' + value % 26) + name;
            value = value / 26 - 1;
        }
        while (value >= 0);
        return name;
    }

    private static string ContentTypesXml() =>
        new XDocument(new XElement(ContentTypes + "Types",
            new XElement(ContentTypes + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
            new XElement(ContentTypes + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
            new XElement(ContentTypes + "Override", new XAttribute("PartName", "/xl/workbook.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
            new XElement(ContentTypes + "Override", new XAttribute("PartName", "/xl/worksheets/sheet1.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"))
        )).ToString(SaveOptions.DisableFormatting);

    private static string RootRels() =>
        new XDocument(new XElement(Relationships + "Relationships",
            new XElement(Relationships + "Relationship",
                new XAttribute("Id", "rId1"),
                new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"),
                new XAttribute("Target", "xl/workbook.xml"))
        )).ToString(SaveOptions.DisableFormatting);

    private static string WorkbookXml() =>
        new XDocument(new XElement(Spreadsheet + "workbook",
            new XAttribute(XNamespace.Xmlns + "r", OfficeRelationships),
            new XElement(Spreadsheet + "sheets",
                new XElement(Spreadsheet + "sheet",
                    new XAttribute("name", "会员"),
                    new XAttribute("sheetId", 1),
                    new XAttribute(OfficeRelationships + "id", "rId1")))
        )).ToString(SaveOptions.DisableFormatting);

    private static string WorkbookRels() =>
        new XDocument(new XElement(Relationships + "Relationships",
            new XElement(Relationships + "Relationship",
                new XAttribute("Id", "rId1"),
                new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"),
                new XAttribute("Target", "worksheets/sheet1.xml"))
        )).ToString(SaveOptions.DisableFormatting);

    private static void Write(ZipArchive zip, string path, string xml)
    {
        var entry = zip.CreateEntry(path);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(xml);
    }
}
