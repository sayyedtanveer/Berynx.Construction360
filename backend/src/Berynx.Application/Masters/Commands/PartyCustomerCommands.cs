using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Masters.Commands;

public sealed record CreatePartyCommand(PartyWrite Request);
public sealed record UpdatePartyCommand(Guid PartyId, PartyWrite Request);
public sealed record DeactivatePartyCommand(Guid PartyId, long Version);
public sealed record MergePartyCommand(Guid PartyId, MergePartyWrite Request);
public sealed record RequestCreditOverrideCommand(Guid PartyId, CreditOverrideWrite Request);
public sealed record CreatePartyBankAccountCommand(PartyBankAccountWrite Request);
public sealed record UpdatePartyBankAccountCommand(Guid BankAccountId, PartyBankAccountUpdate Request);
public sealed record DeactivatePartyBankAccountCommand(Guid BankAccountId, long Version);

public sealed class PartyCustomerCommandHandlers(
    IMasterService masters,
    IMastersWriteStore writeStore,
    ICurrentTenantContext tenant)
{
    public async Task<ApplicationResult> Handle(CreatePartyCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.create", ct);
        await masters.RequireTenantWide(user, "masters.create", ct);
        return await writeStore.CreateParty(user, command.Request, ct);
    }

    public async Task<object> Handle(UpdatePartyCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        return await writeStore.UpdateParty(user, command.PartyId, command.Request, ct);
    }

    public async Task Handle(DeactivatePartyCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.deactivate", ct);
        await masters.RequireTenantWide(user, "masters.deactivate", ct);
        await writeStore.DeactivateParty(user, command.PartyId, command.Version, ct);
    }

    public async Task<object> Handle(MergePartyCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        return await writeStore.MergeParty(user, command.PartyId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(RequestCreditOverrideCommand command, CancellationToken ct)
    {
        var user = await masters.Require("credit.override", ct);
        await masters.RequireTenantWide(user, "credit.override", ct);
        return await writeStore.RequestCreditOverride(user, command.PartyId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(CreatePartyBankAccountCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.create", ct);
        await masters.RequireTenantWide(user, "masters.create", ct);
        return await writeStore.CreatePartyBankAccount(user, tenant.TenantId, command.Request, ct);
    }

    public async Task<object> Handle(UpdatePartyBankAccountCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.edit", ct);
        await masters.RequireTenantWide(user, "masters.edit", ct);
        return await writeStore.UpdatePartyBankAccount(user, tenant.TenantId, command.BankAccountId, command.Request, ct);
    }

    public async Task Handle(DeactivatePartyBankAccountCommand command, CancellationToken ct)
    {
        var user = await masters.Require("masters.deactivate", ct);
        await masters.RequireTenantWide(user, "masters.deactivate", ct);
        await writeStore.DeactivatePartyBankAccount(user, command.BankAccountId, command.Version, ct);
    }
}
