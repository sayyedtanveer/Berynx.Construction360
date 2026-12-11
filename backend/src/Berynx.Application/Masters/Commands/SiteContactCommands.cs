using Berynx.Application.Common;

namespace Berynx.Application.Masters.Commands;

public sealed record CreateSiteCommand(SiteWrite Request);
public sealed record UpdateSiteCommand(Guid SiteId, SiteWrite Request);
public sealed record DeactivateSiteCommand(Guid SiteId, long Version);
public sealed record CreateContactCommand(ContactWrite Request);
public sealed record UpdateContactCommand(Guid ContactId, ContactWrite Request);
public sealed record DeactivateContactCommand(Guid ContactId, long Version);

public sealed class SiteContactCommandHandlers(IMasterService masters, IMastersWriteStore writeStore)
{
    public async Task<ApplicationResult> Handle(CreateSiteCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.create", ct);
        await masters.RequireBranch(user, "masters.create", command.Request.BranchId, command.Request.DefaultPlantId, ct);
        return await writeStore.CreateSite(user, command.Request, ct);
    }

    public async Task<object> Handle(UpdateSiteCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        return await writeStore.UpdateSite(user, command.SiteId, command.Request, ct);
    }

    public async Task Handle(DeactivateSiteCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.deactivate", ct);
        await writeStore.DeactivateSite(user, command.SiteId, command.Version, ct);
    }

    public async Task<ApplicationResult> Handle(CreateContactCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.create", ct);
        await masters.RequireTenantWide(user, "masters.create", ct);
        return await writeStore.CreateContact(user, command.Request, ct);
    }

    public async Task<object> Handle(UpdateContactCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        return await writeStore.UpdateContact(user, command.ContactId, command.Request, ct);
    }

    public async Task Handle(DeactivateContactCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.deactivate", ct);
        await masters.RequireTenantWide(user, "masters.deactivate", ct);
        await writeStore.DeactivateContact(user, command.ContactId, command.Version, ct);
    }
}
