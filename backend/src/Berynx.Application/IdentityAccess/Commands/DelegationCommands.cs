using System.ComponentModel.DataAnnotations;
using Berynx.Application.Tenancy;
using Berynx.Domain.IdentityAccess;

namespace Berynx.Application.IdentityAccess.Commands;

public sealed record CreateDelegationCommand(DelegationRequest Request);
public sealed record RevokeDelegationCommand(Guid DelegationId);

public sealed class CreateDelegationHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task<M02Delegation> Handle(CreateDelegationCommand command, CancellationToken ct)
    {
        await access.Require("approvals.edit", ct);
        await access.Require("approvals.approve", ct);
        var current = await access.CurrentUser(ct);
        var now = DateTimeOffset.UtcNow;
        if (command.Request.DelegateUserId == current.UserId ||
            command.Request.StartsAt < now ||
            command.Request.EndsAt <= command.Request.StartsAt)
            throw new ValidationException(
                "Delegation must be to another user with a valid future date range.");
        return await writeStore.CreateDelegation(tenant.TenantId, current, command.Request, ct);
    }
}

public sealed class RevokeDelegationHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task Handle(RevokeDelegationCommand command, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        await writeStore.RevokeDelegation(tenant.TenantId, current, command.DelegationId, ct);
    }
}
