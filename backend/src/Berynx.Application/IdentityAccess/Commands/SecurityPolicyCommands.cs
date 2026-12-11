using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.IdentityAccess.Commands;

public sealed record UpdateSecurityPolicyCommand(SecurityPolicyWrite Request);

public sealed class UpdateSecurityPolicyHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task<ApplicationResult> Handle(
        UpdateSecurityPolicyCommand command, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "users.manage", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        return await writeStore.UpdateSecurityPolicy(tenant.TenantId, current, command.Request, ct);
    }
}
