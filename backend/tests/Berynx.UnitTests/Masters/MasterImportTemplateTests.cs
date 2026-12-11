using System.ComponentModel.DataAnnotations;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Berynx.Application.Masters.Queries;
using Berynx.Infrastructure.Masters;
using NUnit.Framework;

namespace Berynx.UnitTests.Masters;

public sealed class MasterImportTemplateTests
{
    private readonly FleetCommercialQueryHandlers queries = new(null!, null!);
    private static readonly XNamespace Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    [TestCase("customers", "legalName,tradeName,gstin,pan,customerCategory,city,stateCode,billingAddress,customerGroup,creditLimit,creditDays,creditPolicy,creditStatus")]
    [TestCase("suppliers", "legalName,tradeName,gstin,pan,city,stateCode,billingAddress,isMsme,udyamNumber,tdsCategory")]
    [TestCase("sites", "customerPartyId,branchId,name,address,city,stateCode,gstin,latitude,longitude,accessNotes")]
    [TestCase("products", "code,name,category,hsnCode,baseUnitCode,categoryAttributesJson,qualityReference,traceable")]
    [TestCase("payment-terms", "name,dueDays")]
    [TestCase("units", "unitCode,name,symbol")]
    [TestCase("unit-conversions", "fromUnitCode,toUnitCode,factor")]
    [TestCase("charge-types", "code,name,hsnCode,defaultSurchargeRate,defaultTaxRatePercent")]
    [TestCase("contacts", "party,site,name,role,email,mobile")]
    [TestCase("plants", "supplier,branch,name,address,city,stateCode,capacityPerHour,grades")]
    [TestCase("equipment", "name,equipmentType,pumpType,capacity,capacityUnitCode,owner,insuranceExpiresOn,fitnessExpiresOn")]
    [TestCase("vehicles", "registrationNumber,type,capacity,capacityUnitCode,ownership,transporter,insuranceExpiresOn,pucExpiresOn,fitnessExpiresOn")]
    [TestCase("drivers", "name,mobile,licenceNumber,licenceExpiresOn,vehicleRegistration")]
    [TestCase("transporters", "legalName,tradeName,gstin,pan,city,stateCode,billingAddress")]
    public void ExcelAndCsvDownloadsRetainTheImportColumns(string entityType, string headers)
    {
        var legacy = queries.Handle(new GetImportTemplateQuery(entityType));
        var csv = queries.Handle(new GetImportTemplateQuery(entityType, "csv"));
        var excel = queries.Handle(new GetImportTemplateQuery(entityType, "xlsx"));

        Assert.That(legacy.FileName, Is.EqualTo($"{entityType}-template.csv"));
        Assert.That(legacy.ContentType, Is.EqualTo("text/csv; charset=utf-8"));
        Assert.That(Encoding.UTF8.GetString(legacy.Content), Is.EqualTo(headers + Environment.NewLine));
        Assert.That(csv.Content, Is.EqualTo(legacy.Content));
        Assert.That(excel.FileName, Is.EqualTo($"{entityType}-template.xlsx"));
        Assert.That(excel.ContentType, Is.EqualTo("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"));

        using var stream = new MemoryStream(excel.Content);
        using var archive = new ZipArchive(stream);
        var workbook = Read(archive, "xl/workbook.xml");
        var columns = (entityType == "sites" ? headers.Replace("customerPartyId,branchId", "customer,branch") : headers).Split(',');
        Assert.That(workbook.Descendants(Spreadsheet + "sheet").Select(sheet => (string?)sheet.Attribute("name")),
            Is.EqualTo(new[] { "Data", "Instructions" }));
        var data = Rows(Read(archive, "xl/worksheets/sheet1.xml"));
        var instructions = Rows(Read(archive, "xl/worksheets/sheet2.xml"));

        Assert.That(data, Has.Length.EqualTo(1));
        Assert.That(data[0], Is.EqualTo(columns));
        Assert.That(instructions.Skip(6).Take(columns.Length).Select(row => row[0]), Is.EqualTo(columns));
        Assert.That(instructions[^2], Is.EqualTo(columns));
        Assert.That(instructions[^1].Any(value => !string.IsNullOrWhiteSpace(value)), Is.True);
    }

    [Test]
    public void UnsupportedTemplateFormatIsRejected()
    {
        Assert.Throws<ValidationException>(() => queries.Handle(new GetImportTemplateQuery("customers", "pdf")));
    }

    [Test]
    public void PaymentTermEditWorkbookKeepsOnlyTheEditableFieldsAndProtectedReference()
    {
        var workbook = MasterImportTemplateWorkbook.PaymentTermEdits([["Net 30", "30", "protected-reference"]]);
        using var archive = new ZipArchive(new MemoryStream(workbook.Content));
        var rows = Rows(Read(archive, "xl/worksheets/sheet1.xml"));

        Assert.That(workbook.FileName, Is.EqualTo("payment-term-edits.xlsx"));
        Assert.That(rows[0], Is.EqualTo(new[] { "name", "dueDays", "rowReference" }));
        Assert.That(rows[1], Is.EqualTo(new[] { "Net 30", "30", "protected-reference" }));
    }

    [Test]
    public void InitialWorkbookIncludesSupportedMastersInDependencyOrder()
    {
        var file = queries.GetInitialSetupWorkbook();
        Assert.That(file.FileName, Is.EqualTo("initial-master-setup.xlsx"));
        using var archive = new ZipArchive(new MemoryStream(file.Content));
        var names = Read(archive, "xl/workbook.xml").Descendants(Spreadsheet + "sheet")
            .Select(sheet => (string?)sheet.Attribute("name"));
        Assert.That(names, Is.EqualTo(new[] { "units", "unit-conversions", "payment-terms", "charge-types",
            "customers", "suppliers", "sites", "products", "contacts", "plants", "transporters", "equipment", "vehicles", "drivers", "Instructions" }));
        Assert.That(Rows(Read(archive, "xl/worksheets/sheet7.xml")).Single().Take(2),
            Is.EqualTo(new[] { "customer", "branch" }));
        Assert.That(Rows(Read(archive, "xl/worksheets/sheet15.xml"))[3].Single(), Does.Contain("dependency order"));
    }

    [Test]
    public async Task InitialWorkbookIgnoresBlankTabsAndPreservesSourceRowNumbers()
    {
        using var workbook = new MemoryStream();
        await workbook.WriteAsync(queries.GetInitialSetupWorkbook().Content);
        workbook.Position = 0;
        using (var archive = new ZipArchive(workbook, ZipArchiveMode.Update, true))
        {
            const string path = "xl/worksheets/sheet1.xml";
            var sheet = Read(archive, path);
            sheet.Descendants(Spreadsheet + "sheetData").Single().Add(new XElement(Spreadsheet + "row",
                new XAttribute("r", 7), new[] { "TST", "Test Unit", "tst" }.Select((value, index) =>
                    new XElement(Spreadsheet + "c", new XAttribute("r", $"{(char)('A' + index)}7"),
                        new XAttribute("t", "inlineStr"), new XElement(Spreadsheet + "is", new XElement(Spreadsheet + "t", value))))));
            archive.GetEntry(path)!.Delete();
            using var output = archive.CreateEntry(path).Open();
            sheet.Save(output);
        }
        workbook.Position = 0;

        var sheetResult = (await EfMastersWriteStore.ReadInitialSetup(workbook, CancellationToken.None)).Single();
        Assert.That(sheetResult.EntityType, Is.EqualTo("units"));
        Assert.That(sheetResult.Rows.Single().Number, Is.EqualTo(7));
        Assert.That(sheetResult.Rows.Single().Fields["unitcode"], Is.EqualTo("TST"));
    }

    private static XDocument Read(ZipArchive archive, string path)
    {
        using var entry = archive.GetEntry(path)!.Open();
        return XDocument.Load(entry);
    }

    private static string[][] Rows(XDocument worksheet) =>
        worksheet.Descendants(Spreadsheet + "row")
            .Select(row => row.Descendants(Spreadsheet + "t").Select(cell => cell.Value).ToArray())
            .ToArray();
}
