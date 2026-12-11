using System.ComponentModel.DataAnnotations;
using Berynx.Application.Tenancy;
using Berynx.Domain.IdentityAccess;

namespace Berynx.Application.IdentityAccess.Commands;

public sealed record UpdateProfileCommand(ProfileWrite Request);
public sealed record RecordMfaAuditCommand(M02User Actor, string Action);

public sealed class UpdateProfileHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task<UpdateProfileResult> Handle(UpdateProfileCommand command, CancellationToken ct)
    {
        await access.Require("profile.edit", ct);
        if (string.IsNullOrWhiteSpace(command.Request.DisplayName) ||
            command.Request.DisplayName.Trim().Length > 150)
            throw new ValidationException("Enter a name up to 150 characters.");
        var user = await access.CurrentUser(ct);
        return await writeStore.UpdateProfile(tenant.TenantId, user, command.Request, ct);
    }
}

public sealed class RecordMfaAuditHandler(
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task Handle(RecordMfaAuditCommand command, CancellationToken ct)
    {
        await writeStore.RecordMfaAudit(tenant.TenantId, command.Actor, command.Action, ct);
    }
}
