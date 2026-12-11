using Berynx.Application.Tenancy;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;

namespace Berynx.UnitTests.Gst;

public sealed class FiledGstPeriodTests
{
    [TestCase("M07", "Purchase", true)]
    [TestCase("M10", "Sales", true)]
    [TestCase("M11", "CreditNote", true)]
    [TestCase("M11", "DebitNote", true)]
    [TestCase("M07", "Payment", false)]
    [TestCase("M11", "Receipt", false)]
    [TestCase("M11", "Payment", false)]
    [TestCase("M11", "Journal", false)]
    [TestCase("M14", "Expense", false)]
    [TestCase("Manual", "Journal", false)]
    public void Only_existing_gst_document_voucher_types_affect_filing(string module, string voucherType, bool expected) =>
        Assert.That(M12PostingEngine.IsGstSource(module, voucherType), Is.EqualTo(expected));

    [Test]
    public void Filed_period_query_matches_both_bounds_and_tenant_offline()
    {
        var tenantId = Guid.NewGuid();
        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(x => x.TenantId).Returns(tenantId);
        var options = new DbContextOptionsBuilder<BerynxDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=translation_only;Username=unused").Options;
        using var db = new BerynxDbContext(options, tenant.Object);

        var sql = M12PostingEngine.FiledGstPeriods(db, tenantId, new DateOnly(2026, 12, 1)).ToQueryString();

        Assert.That(sql, Does.Contain("m13_gst_period").And.Contain("\"TenantId\"").And.Contain("'Filed'")
            .And.Contain("\"PeriodStart\" <=").And.Contain("\"PeriodEnd\" >="));
    }
}
