using Berynx.Application.Dashboard.Queries;
using Berynx.Infrastructure.Dashboard;

namespace Berynx.Api.Dashboard;

public static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/home", async (DateOnly? from, DateOnly? to,
            DashboardQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new GetDashboardHomeQuery(from, to), ct)));
        api.MapGet("/briefing", async (Guid? branchId, EfOwnerBriefing briefing, CancellationToken ct) =>
            Results.Ok(await briefing.Read(branchId, ct)));
    }
}
