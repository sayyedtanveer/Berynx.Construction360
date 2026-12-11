using Berynx.Application.Tenancy;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace Berynx.UnitTests.Onboarding;

public sealed class CalendarDocumentNumberTests
{
    private sealed record TenantScope(Guid TenantId) : ICurrentTenantContext;

    [TestCase("Enquiry", "ENQ-2026-000017")]
    [TestCase("Quotation", "QT-2026-000017")]
    [TestCase("SalesOrder", "SO-2026-000017")]
    [TestCase("Product", "PRD-2026-000017")]
    public void SharedAllocatorPreservesExistingDocumentFormats(string document, string expected)
    {
        Assert.That(CalendarDocumentNumbers.Format(Enum.Parse<CalendarDocument>(document), 2026, 17),
            Is.EqualTo(expected));
    }

    [Test]
    public async Task NumberAllocationRequiresTheDocumentTransaction()
    {
        var scope = new TenantScope(Guid.NewGuid());
        var options = new DbContextOptionsBuilder<BerynxDbContext>().UseNpgsql().Options;
        await using var db = new BerynxDbContext(options, scope);

        Assert.That(async () => await CalendarDocumentNumbers.Assign(db, scope.TenantId,
                CalendarDocument.Quotation, 2026, CancellationToken.None),
            Throws.InvalidOperationException.With.Message.EqualTo("A document transaction is required."));
    }
}
