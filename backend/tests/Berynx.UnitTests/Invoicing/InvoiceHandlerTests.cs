using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Invoicing;
using Berynx.Application.Invoicing.Commands.CreateInvoiceDraft;
using Berynx.Application.Invoicing.Commands.UpdateInvoicingSettings;
using Berynx.Application.Invoicing.Queries.GetInvoiceById;
using Berynx.Application.Tenancy;
using Berynx.Domain.IdentityAccess;
using Moq;
using NUnit.Framework;

namespace Berynx.UnitTests.Invoicing;

[TestFixture]
public sealed class InvoiceHandlerTests
{
    private static M02User Actor(Guid userId) => new() { UserId = userId, TenantId = Guid.NewGuid(), Status = "Active" };

    [Test]
    public void Create_invoice_draft_handler_validates_challan_ids_and_idempotency_before_store()
    {
        var userId = Guid.NewGuid();
        var access = new Mock<ITenantModuleAccess>();
        access.Setup(x => x.CurrentUser(It.IsAny<CancellationToken>())).ReturnsAsync(Actor(userId));
        var tenant = new Mock<ICurrentTenantContext>();
        var store = new Mock<IInvoiceWriteStore>();
        var handler = new CreateInvoiceDraftHandler(access.Object, tenant.Object, store.Object);

        Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(
            new CreateInvoiceDraftCommand(new M10CreateDraftRequest([], new DateOnly(2026, 6, 15), null, "key-1")),
            CancellationToken.None));

        var dupId = Guid.NewGuid();
        Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(
            new CreateInvoiceDraftCommand(new M10CreateDraftRequest([dupId, dupId], new DateOnly(2026, 6, 15), null, "key-2")),
            CancellationToken.None));

        store.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Get_invoice_by_id_handler_enforces_branch_scope()
    {
        var userId = Guid.NewGuid();
        var allowedBranch = Guid.NewGuid();
        var otherBranch = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();

        var access = new Mock<ITenantModuleAccess>();
        access.Setup(x => x.CurrentUser(It.IsAny<CancellationToken>())).ReturnsAsync(Actor(userId));
        access.Setup(x => x.Scopes(userId, "m10.invoices.view", It.IsAny<CancellationToken>()))
            .ReturnsAsync([("Branch", allowedBranch)]);

        var readStore = new Mock<IInvoiceReadStore>();
        readStore.Setup(x => x.GetInvoiceDetailAsync(invoiceId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InvoiceDetailReadModel(otherBranch, new { }));

        var handler = new GetInvoiceByIdHandler(access.Object, readStore.Object);
        var result = await handler.HandleAsync(new GetInvoiceByIdQuery(invoiceId), CancellationToken.None);

        Assert.That(result.Kind, Is.EqualTo(ApplicationResultKind.Forbid));
    }

    [Test]
    public async Task Update_invoicing_settings_handler_requires_all_scope_and_positive_tcs_when_enabled()
    {
        var userId = Guid.NewGuid();
        var access = new Mock<ITenantModuleAccess>();
        access.Setup(x => x.CurrentUser(It.IsAny<CancellationToken>())).ReturnsAsync(Actor(userId));
        access.Setup(x => x.Scopes(userId, "m10.invoices.post", It.IsAny<CancellationToken>()))
            .ReturnsAsync([("Branch", Guid.NewGuid())]);

        var writeStore = new Mock<IInvoiceWriteStore>();
        var handler = new UpdateInvoicingSettingsHandler(access.Object, writeStore.Object);

        var forbidden = await handler.HandleAsync(
            new UpdateInvoicingSettingsCommand(new M10UpdateSettingsRequest(1, true, 5000000m, 0.1m, 24)),
            CancellationToken.None);
        Assert.That(forbidden.Kind, Is.EqualTo(ApplicationResultKind.Forbid));

        access.Setup(x => x.Scopes(userId, "m10.invoices.post", It.IsAny<CancellationToken>()))
            .ReturnsAsync([("All", null)]);
        await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(
            new UpdateInvoicingSettingsCommand(new M10UpdateSettingsRequest(1, true, 0m, 0.1m, 24)),
            CancellationToken.None));
    }
}
