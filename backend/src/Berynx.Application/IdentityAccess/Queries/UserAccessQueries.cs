using Berynx.Application.Tenancy;

namespace Berynx.Application.IdentityAccess.Queries;

public sealed record GetUsersQuery;
public sealed record GetScopesQuery;
public sealed record GetUserContextQuery;
public sealed record GetUserOpenTasksQuery(Guid UserId);

public sealed class GetUsersHandler(IM02Access access, IIdentityAccessReadStore readStore)
{
    public async Task<IReadOnlyList<UserListItemDto>> Handle(GetUsersQuery query, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "users.view", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        return await readStore.GetUsers(ct);
    }
}

public sealed class GetScopesHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessReadStore readStore)
{
    public async Task<ScopesDto> Handle(GetScopesQuery query, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "users.view", null, null, null, ct) &&
            !await access.CanAccess(current.UserId, "users.create", null, null, null, ct))
            throw new UnauthorizedAccessException();
        return await readStore.GetScopes(tenant.TenantId, ct);
    }
}

public sealed class GetUserContextHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessReadStore readStore)
{
    public async Task<UserContextDto> Handle(GetUserContextQuery query, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        return await readStore.GetUserContext(tenant.TenantId, current, ct);
    }
}

public sealed class GetUserOpenTasksHandler(
    IM02Access access,
    IIdentityAccessReadStore readStore,
    IEnumerable<IM02TaskReassignmentProvider> providers)
{
    public async Task<IReadOnlyList<M02OpenTask>> Handle(GetUserOpenTasksQuery query, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "users.edit", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        if (!await readStore.UserExists(query.UserId, ct))
            throw new KeyNotFoundException();
        var tasks = new List<M02OpenTask>();
        foreach (var provider in providers)
            tasks.AddRange(await provider.OpenTasks(query.UserId, ct));
        return tasks;
    }
}
