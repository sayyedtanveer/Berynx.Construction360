using System.ComponentModel.DataAnnotations;
using Berynx.Infrastructure.Masters;
using NUnit.Framework;

namespace Berynx.UnitTests.Masters;

public sealed class ProductEditImportTests
{
    [TestCase("name", '\0')]
    [TestCase("qualityreference", '\u000B')]
    public void ProductEditRejectsTextThatCannotBeExportedToExcel(string column, char invalidCharacter)
    {
        var row = new Dictionary<string, string>
        {
            ["name"] = "Example product",
            ["qualityreference"] = "Quality reference"
        };
        row[column] = $"Before{invalidCharacter}after";

        var error = Assert.Throws<ValidationException>(() => EfMastersWriteStore.ValidateProductEditText(row));

        Assert.That(error!.Message, Does.Contain("Excel"));
    }

    [Test]
    public void ProductEditAcceptsUnicodeNameAndClearingQualityReference()
    {
        var row = new Dictionary<string, string>
        {
            ["name"] = "सिमेंट — Grade 53",
            ["qualityreference"] = ""
        };

        Assert.DoesNotThrow(() => EfMastersWriteStore.ValidateProductEditText(row));
    }
}
