namespace Berynx.Application.IdentityAccess.Queries;

public sealed record GetRolesQuery;

public sealed class GetRolesHandler(IM02Access access, IIdentityAccessReadStore readStore)
{
    public async Task<RolesCatalogDto> Handle(GetRolesQuery query, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "roles.view", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        return await readStore.GetRoles(ct);
    }
}
