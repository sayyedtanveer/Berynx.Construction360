using System.ComponentModel.DataAnnotations;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Dashboard.Queries;

public sealed record GetDashboardHomeQuery(DateOnly? From, DateOnly? To);

public sealed class DashboardQueryHandlers(
    ITenantModuleAccess access,
    IDashboardReadStore readStore)
{
    public async Task<object> Handle(GetDashboardHomeQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M15", "m15.dashboard.view", ct);
        var start = query.From ?? new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
        var end = query.To ?? DateOnly.FromDateTime(DateTime.UtcNow);
        if (start > end || end.DayNumber - start.DayNumber > 370)
            throw new ValidationException("Dashboard date range is invalid or exceeds 371 days.");
        var scopes = await access.Scopes(actor.UserId, "m15.dashboard.view", ct);
        var costScopes = await access.Scopes(actor.UserId, "global.view_cost", ct);
        return await readStore.GetHomeAsync(actor.UserId, start, end, scopes, costScopes, ct);
    }
}
