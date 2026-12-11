using System.IO.Compression;
using System.Xml.Linq;
using Berynx.Application.Masters.Queries;
using Berynx.Infrastructure.Masters;
using NUnit.Framework;

namespace Berynx.UnitTests.Procurement;

public sealed class SupplierOfferWorkbookTests
{
    [Test]
    public async Task Workbook_roundtrip_preserves_zero_and_blank_cost_as_distinct_inputs()
    {
        using var workbook = new MemoryStream(MasterImportTemplateWorkbook.Create(
            ["supplier", "productCode", "freight", "tax", "rowReference"], [],
            [["Supply Co", "RMC-30", "0", "", "opaque-edit-reference"]]));
        var rows = await EfMastersWriteStore.ReadSupplierOfferWorkbook(workbook, CancellationToken.None);

        Assert.That(rows.Single().RowNumber, Is.EqualTo(2));
        Assert.That(rows.Single().Values["productcode"], Is.EqualTo("RMC-30"));
        Assert.That(rows.Single().Values["freight"], Is.EqualTo("0"));
        Assert.That(rows.Single().Values["tax"], Is.Empty);
        Assert.That(rows.Single().Values["rowreference"], Is.EqualTo("opaque-edit-reference"));
    }

    [Test]
    public async Task Workbook_rejects_formula_cells()
    {
        using var workbook = new MemoryStream();
        using (var archive = new ZipArchive(workbook, ZipArchiveMode.Create, true))
        using (var worksheet = archive.CreateEntry("xl/worksheets/sheet1.xml").Open())
        {
            new XElement("worksheet", new XElement("row", new XElement("c", new XAttribute("r", "A1"),
                new XElement("f", "1+2"), new XElement("v", "3")))).Save(worksheet);
        }
        workbook.Position = 0;

        var error = await Assert.ThrowsAsync<System.ComponentModel.DataAnnotations.ValidationException>(async () =>
            await EfMastersWriteStore.ReadSupplierOfferWorkbook(workbook, CancellationToken.None));
        Assert.That(error!.Message, Does.Contain("formula"));
    }
}
