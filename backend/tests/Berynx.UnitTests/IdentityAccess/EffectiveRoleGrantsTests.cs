using Berynx.Application.Tenancy;
using Berynx.Infrastructure.IdentityAccess;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;

namespace Berynx.UnitTests.IdentityAccess;

public sealed class EffectiveRoleGrantsTests
{
    [Test]
    public void Effective_grant_query_translates_protected_admin_licence_and_read_guards()
    {
        var tenantId = Guid.NewGuid();
        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(x => x.TenantId).Returns(tenantId);
        using var db = new BerynxDbContext(new DbContextOptionsBuilder<BerynxDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=translation_only;Username=unused").Options, tenant.Object);

        var sql = EffectiveRoleGrants.ForUser(db, tenantId, Guid.NewGuid(), ["M07"])
            .Where(x => x.Permission == "m07.purchase_orders.view").ToQueryString();
        Assert.That(sql, Does.Contain("UNION").And.Contain("TenantAdmin").And.Contain("IsSystem")
            .And.Contain("ScopeType").And.Contain("M07").And.Contain("global."));
    }
}
