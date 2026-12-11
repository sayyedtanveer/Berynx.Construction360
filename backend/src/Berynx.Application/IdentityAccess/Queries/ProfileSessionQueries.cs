namespace Berynx.Application.IdentityAccess.Queries;

public sealed record GetProfileQuery(Guid CurrentSessionId);
public sealed record GetActiveSessionsQuery(Guid CurrentSessionId, int IdleMinutes);

public sealed class GetProfileHandler(IM02Access access, IIdentityAccessReadStore readStore)
{
    public async Task<UserProfileDto> Handle(GetProfileQuery query, CancellationToken ct)
    {
        var user = await access.CurrentUser(ct);
        return await readStore.GetProfile(user, query.CurrentSessionId, ct);
    }
}

public sealed class GetActiveSessionsHandler(IM02Access access, IIdentityAccessReadStore readStore)
{
    public async Task<IReadOnlyList<AuthSessionDto>> Handle(GetActiveSessionsQuery query, CancellationToken ct)
    {
        var user = await access.CurrentUser(ct);
        return await readStore.GetActiveSessions(user.UserId, query.CurrentSessionId, query.IdleMinutes, ct);
    }
}
