namespace Berynx.Application.Dashboard;

public interface IDashboardReadStore
{
    Task<object> GetHomeAsync(
        Guid actorUserId,
        DateOnly start,
        DateOnly end,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> costScopes,
        CancellationToken ct);
}
