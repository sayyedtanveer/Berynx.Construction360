using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Quality.Queries;

public sealed record ListQualityTripOptionsQuery;
public sealed record ListQualitySamplesQuery;
public sealed record ListQualityCriteriaQuery;
public sealed record ListQualityDisputesQuery;
public sealed record GetDisputeHistoryQuery(Guid DisputeId);
public sealed record GetSampleHistoryQuery(Guid SampleId);
public sealed record GetQualityReportQuery;

public sealed class QualityQueryHandlers(
    ITenantModuleAccess access,
    IQualityReadStore readStore)
{
    public async Task<IReadOnlyList<object>> Handle(ListQualityTripOptionsQuery _, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M19", "m19.samples.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m19.samples.view", ct);
        return await readStore.ListTripOptionsAsync(actor.UserId, scopes, ct);
    }

    public async Task<IReadOnlyList<object>> Handle(ListQualitySamplesQuery _, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M19", "m19.samples.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m19.samples.view", ct);
        return await readStore.ListSamplesAsync(actor.UserId, scopes, ct);
    }

    public async Task<IReadOnlyList<object>> Handle(ListQualityCriteriaQuery _, CancellationToken ct)
    {
        await access.CurrentUser(ct);
        await access.Require("M19", "m19.criteria.view", ct);
        return await readStore.ListCriteriaAsync(ct);
    }

    public async Task<IReadOnlyList<object>> Handle(ListQualityDisputesQuery _, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M19", "m19.disputes.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m19.disputes.view", ct);
        return await readStore.ListDisputesAsync(actor.UserId, scopes, ct);
    }

    public async Task<ApplicationResult> Handle(GetDisputeHistoryQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M19", "m19.disputes.view", ct);
        return await readStore.GetDisputeHistoryAsync(actor.UserId, query.DisputeId, ct);
    }

    public async Task<ApplicationResult> Handle(GetSampleHistoryQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M19", "m19.samples.view", ct);
        return await readStore.GetSampleHistoryAsync(actor.UserId, query.SampleId, ct);
    }

    public async Task<object> Handle(GetQualityReportQuery _, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M19", "m19.reports.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m19.reports.view", ct);
        return await readStore.GetQualityReportAsync(actor.UserId, scopes, ct);
    }
}
