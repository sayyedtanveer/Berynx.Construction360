using Berynx.Application.Tenancy;

namespace Berynx.Application.IdentityAccess.Queries;

public sealed record GetSecurityPolicyQuery;

public sealed class GetSecurityPolicyHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessReadStore readStore)
{
    public async Task<SecurityPolicyDto> Handle(GetSecurityPolicyQuery query, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "users.view", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        return await readStore.GetSecurityPolicy(tenant.TenantId, ct);
    }
}
