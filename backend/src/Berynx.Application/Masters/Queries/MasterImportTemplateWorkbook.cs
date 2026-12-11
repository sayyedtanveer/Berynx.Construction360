using System.IO.Compression;
using System.Xml.Linq;

namespace Berynx.Application.Masters.Queries;

public static class MasterImportTemplateWorkbook
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private static readonly XNamespace Spreadsheet =
        "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace DocumentRelationships =
        "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelationships =
        "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace ContentTypes =
        "http://schemas.openxmlformats.org/package/2006/content-types";

    public static ImportTemplateFile ProductEdits(IEnumerable<string[]> rows)
    {
        var content = Create(["code", "name", "qualityReference", "rowReference"],
            [
                ["Edit product names and quality references on the Data sheet."],
                ["Keep the code and row reference as exported. Remove any rows you do not want to review."],
                ["An empty quality reference clears the current value."],
                ["Upload under Edit existing products. If a product changed since export, export it again."],
            ], rows);
        return new("product-edits.xlsx", content, ContentType);
    }

    public static ImportTemplateFile PaymentTermEdits(IEnumerable<string[]> rows)
    {
        var content = Create(["name", "dueDays", "rowReference"],
            [
                ["Edit names and due days on the Data sheet. Use whole days from 0 to 3650."],
                ["Keep each row reference as exported. Remove rows you do not want to review."],
                ["Upload under Edit existing payment terms. Re-export any term that changed after export."],
            ], rows);
        return new("payment-term-edits.xlsx", content, ContentType);
    }

    public static byte[] Create(string[] headers, IEnumerable<string[]> instructions, IEnumerable<string[]>? rows = null) =>
        CreateSheets([
            ("Data", DataWorksheet(headers, rows ?? [])),
            ("Instructions", Worksheet(instructions, false, 28, 18, 95, 38)),
        ]);

    public static ImportTemplateFile InitialSetup(IEnumerable<(string Name, string[] Headers)> masters,
        IEnumerable<string[]> instructions)
    {
        var sheets = masters.Select(master => (master.Name, DataWorksheet(master.Headers, []))).ToList();
        sheets.Add(("Instructions", Worksheet(instructions, false, 28, 18, 95, 38)));
        return new("initial-master-setup.xlsx", CreateSheets(sheets), ContentType);
    }

    private static byte[] CreateSheets(IReadOnlyList<(string Name, XElement Contents)> sheets)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(archive, "[Content_Types].xml", new XElement(ContentTypes + "Types",
                new XElement(ContentTypes + "Default", new XAttribute("Extension", "rels"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                Override("/xl/workbook.xml", "sheet.main"), Override("/xl/styles.xml", "styles"),
                sheets.Select((_, index) => Override($"/xl/worksheets/sheet{index + 1}.xml", "worksheet"))));
            Write(archive, "_rels/.rels", new XElement(PackageRelationships + "Relationships",
                Relationship("rId1", "officeDocument", "xl/workbook.xml")));
            Write(archive, "xl/workbook.xml", new XElement(Spreadsheet + "workbook",
                new XAttribute(XNamespace.Xmlns + "r", DocumentRelationships.NamespaceName),
                new XElement(Spreadsheet + "sheets", sheets.Select((sheet, index) => Sheet(sheet.Name, index + 1)))));
            Write(archive, "xl/_rels/workbook.xml.rels", new XElement(PackageRelationships + "Relationships",
                sheets.Select((_, index) => Relationship($"rId{index + 1}", "worksheet", $"worksheets/sheet{index + 1}.xml")),
                Relationship($"rId{sheets.Count + 1}", "styles", "styles.xml")));
            Write(archive, "xl/styles.xml", Styles());
            for (var index = 0; index < sheets.Count; index++)
                Write(archive, $"xl/worksheets/sheet{index + 1}.xml", sheets[index].Contents);
        }

        return stream.ToArray();
    }

    private static XElement Override(string path, string type) => new(ContentTypes + "Override",
        new XAttribute("PartName", path),
        new XAttribute("ContentType", $"application/vnd.openxmlformats-officedocument.spreadsheetml.{type}+xml"));

    private static XElement Relationship(string id, string type, string target) =>
        new(PackageRelationships + "Relationship", new XAttribute("Id", id),
            new XAttribute("Type", $"{DocumentRelationships.NamespaceName}/{type}"),
            new XAttribute("Target", target));

    private static XElement Sheet(string name, int id) => new(Spreadsheet + "sheet",
        new XAttribute("name", name), new XAttribute("sheetId", id),
        new XAttribute(DocumentRelationships + "id", $"rId{id}"));

    private static XElement DataWorksheet(string[] headers, IEnumerable<string[]> rows)
    {
        var worksheet = Worksheet([headers, .. rows], true, 24);
        var validations = headers.Select((header, index) => (Values: Choices(header), Index: index))
            .Where(column => column.Values is not null)
            .Select(column => new XElement(Spreadsheet + "dataValidation",
                new XAttribute("type", "list"), new XAttribute("allowBlank", "1"),
                new XAttribute("showErrorMessage", "1"),
                new XAttribute("sqref", $"{(char)('A' + column.Index)}2:{(char)('A' + column.Index)}5001"),
                new XElement(Spreadsheet + "formula1", $"\"{column.Values}\"")))
            .ToArray();
        if (validations.Length > 0)
            worksheet.Add(new XElement(Spreadsheet + "dataValidations", new XAttribute("count", validations.Length), validations));
        return worksheet;
    }

    private static string? Choices(string header) => header switch
    {
        "creditPolicy" => "Warn,SoftBlock,HardBlock",
        "creditStatus" => "Active,OnHold,Blocked",
        "ownership" => "Own,Hired",
        "isMsme" or "traceable" => "true,false",
        _ => null
    };

    private static XElement Styles() => new(Spreadsheet + "styleSheet",
        new XElement(Spreadsheet + "fonts", new XAttribute("count", 1), new XElement(Spreadsheet + "font")),
        new XElement(Spreadsheet + "fills", new XAttribute("count", 2),
            new XElement(Spreadsheet + "fill", new XElement(Spreadsheet + "patternFill", new XAttribute("patternType", "none"))),
            new XElement(Spreadsheet + "fill", new XElement(Spreadsheet + "patternFill", new XAttribute("patternType", "gray125")))),
        new XElement(Spreadsheet + "borders", new XAttribute("count", 1), new XElement(Spreadsheet + "border")),
        new XElement(Spreadsheet + "cellStyleXfs", new XAttribute("count", 1), Format(0)),
        new XElement(Spreadsheet + "cellXfs", new XAttribute("count", 2), Format(0), Format(49, true)));

    private static XElement Format(int numberFormat, bool text = false) => new(Spreadsheet + "xf",
        new XAttribute("numFmtId", numberFormat), new XAttribute("fontId", 0),
        new XAttribute("fillId", 0), new XAttribute("borderId", 0),
        text ? new XAttribute("applyNumberFormat", "1") : null);

    private static XElement Worksheet(IEnumerable<string[]> rows, bool textColumns, params int[] widths) =>
        new(Spreadsheet + "worksheet",
            new XElement(Spreadsheet + "sheetFormatPr", new XAttribute("defaultColWidth", widths[0])),
            new XElement(Spreadsheet + "cols", widths.Select((width, index) =>
                new XElement(Spreadsheet + "col", new XAttribute("min", index + 1),
                    new XAttribute("max", textColumns ? 16_384 : index + 1), new XAttribute("width", width),
                    new XAttribute("customWidth", 1), textColumns ? new XAttribute("style", 1) : null))),
            new XElement(Spreadsheet + "sheetData", rows.Select((row, rowIndex) =>
                new XElement(Spreadsheet + "row", new XAttribute("r", rowIndex + 1),
                    row.Select((value, columnIndex) => new XElement(Spreadsheet + "c",
                        new XAttribute("r", $"{(char)('A' + columnIndex)}{rowIndex + 1}"),
                        new XAttribute("t", "inlineStr"),
                        new XElement(Spreadsheet + "is", new XElement(Spreadsheet + "t", value))))))));

    private static void Write(ZipArchive archive, string path, XElement content)
    {
        using var part = archive.CreateEntry(path).Open();
        new XDocument(content).Save(part);
    }
}
