using Berynx.Application.Gst;
using Berynx.Application.Tenancy;
using Berynx.Domain.Invoicing;
using Berynx.Infrastructure.Gst;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;

namespace Berynx.UnitTests.Gst;

public sealed class GstDocumentRegisterTests
{
    private static readonly DateOnly Period = new(2026, 12, 1);
    private static readonly DateTimeOffset CheckedAt = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public void Shows_recorded_state_only_and_preserves_cancelled_previously_posted_documents()
    {
        var source = new[]
        {
            Invoice("required", "Posted", "Required"),
            Invoice("unspecified", "Posted", "Not prepared"),
            Invoice("cancelled", "Cancelled", "Cancelled", irn: "IRN-1", number: "EW-01", validUntil: CheckedAt),
            Invoice("current", "Posted", "Generated", irn: "IRN-2", number: "EW-02", validUntil: CheckedAt.AddDays(1)),
            Invoice("unknown expiry", "Posted", "Generated", irn: "IRN-3", number: "EW-03"),
            Invoice("draft", "Draft", "Not prepared"),
            Invoice("never posted", "Cancelled", "Not prepared", posted: false),
        };
        var filtered = EfGstReadStore.FilterDocumentRegister(source.AsQueryable(), new(Period, null, null), CheckedAt)
            .ToDictionary(x => x.Number);

        Assert.That(filtered.Keys, Is.EquivalentTo(new[] { "required", "unspecified", "cancelled", "current", "unknown expiry" }));
        Assert.That(filtered["required"].IrnStatus, Is.EqualTo("required-missing"));
        Assert.That(filtered["unspecified"].IrnStatus, Is.EqualTo("not-recorded"));
        Assert.That(filtered["cancelled"].IrnStatus, Is.EqualTo("cancelled"));
        Assert.That(filtered["cancelled"].EwayStatus, Is.EqualTo("validity-ended"));
        Assert.That(filtered["current"].EwayStatus, Is.EqualTo("validity-current"));
        Assert.That(filtered["unknown expiry"].EwayStatus, Is.EqualTo("validity-not-recorded"));
    }

    [Test]
    public void Filters_use_the_same_projection_and_sort_upcoming_validity_first()
    {
        var source = new[]
        {
            Invoice("later", "Posted", "Generated", irn: "IRN-1", number: "EW-01", validUntil: CheckedAt.AddHours(4)),
            Invoice("sooner", "Posted", "Generated", irn: "IRN-2", number: "EW-02", validUntil: CheckedAt.AddHours(2)),
            Invoice("earliest no IRN", "Posted", "Required", number: "EW-03", validUntil: CheckedAt.AddHours(1)),
        };
        var rows = EfGstReadStore.FilterDocumentRegister(source.AsQueryable(), new(Period, "recorded", "validity-current"), CheckedAt)
            .Select(x => x.Number).ToArray();
        Assert.That(rows, Is.EqualTo(new[] { "sooner", "later" }));
    }

    [Test]
    public void Register_filter_translates_tenant_branch_and_recorded_validity_offline()
    {
        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(x => x.TenantId).Returns(Guid.NewGuid());
        var options = new DbContextOptionsBuilder<BerynxDbContext>().UseNpgsql(
            "Host=127.0.0.1;Port=1;Database=translation_only;Username=unused").Options;
        using var db = new BerynxDbContext(options, tenant.Object);
        var sql = EfGstReadStore.DocumentRegisterSources(db, new(Period, "required-missing", "validity-current"), CheckedAt,
                [("Branch", Guid.NewGuid())]).Take(25).ToQueryString();
        Assert.That(sql, Does.Contain("TenantId").And.Contain("BranchId").And.Contain("PostedAt")
            .And.Contain("EInvoiceStatus").And.Contain("EwayBillValidUntil").And.Contain("ORDER BY").And.Contain("LIMIT"));
    }

    private static M10Invoice Invoice(string name, string status, string eInvoiceStatus, string? irn = null,
        string? number = null, DateTimeOffset? validUntil = null, bool posted = true) => new()
    {
        InvoiceId = Guid.NewGuid(), InvoiceDate = Period.AddDays(3), Number = name,
        Status = status, EInvoiceStatus = eInvoiceStatus, PostedAt = posted ? CheckedAt : null,
        Irn = irn, EwayBillNumber = number, EwayBillValidUntil = validUntil,
    };
}
