using Berynx.Application.Common;

namespace Berynx.Application.Onboarding.Queries;

public sealed record ListTenantsQuery(int? Page);
public sealed record GetTenantViewQuery;
public sealed record GetTenantUsageQuery;
public sealed record GetOpeningBalancesQuery;
public sealed record ListPlansQuery;
public sealed record ListModulesQuery;
public sealed record GetPlatformTenantDetailQuery(Guid TenantId);
public sealed record GetPlatformTenantAuditQuery(Guid TenantId);

public sealed class ListTenantsHandler(IOnboardingReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(ListTenantsQuery query, CancellationToken ct) =>
        ApplicationResult.Ok(await readStore.ListTenantsAsync(query.Page, ct));
}

public sealed class GetTenantViewHandler(IOnboardingReadStore readStore)
{
    public Task<object> HandleAsync(GetTenantViewQuery _, CancellationToken ct) =>
        readStore.GetTenantViewAsync(ct);
}

public sealed class GetTenantUsageHandler(IOnboardingReadStore readStore)
{
    public Task<object> HandleAsync(GetTenantUsageQuery _, CancellationToken ct) =>
        readStore.GetTenantUsageAsync(ct);
}

public sealed class GetOpeningBalancesHandler(IOnboardingReadStore readStore)
{
    public Task<object> HandleAsync(GetOpeningBalancesQuery _, CancellationToken ct) =>
        readStore.GetOpeningBalancesAsync(ct);
}

public sealed class ListPlansHandler(IOnboardingReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(ListPlansQuery _, CancellationToken ct) =>
        ApplicationResult.Ok(await readStore.ListPlansAsync(ct));
}

public sealed class ListModulesHandler(IOnboardingReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(ListModulesQuery _, CancellationToken ct) =>
        ApplicationResult.Ok(await readStore.ListModulesAsync(ct));
}

public sealed class GetPlatformTenantDetailHandler(IOnboardingReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetPlatformTenantDetailQuery query, CancellationToken ct)
    {
        var detail = await readStore.GetPlatformTenantDetailAsync(query.TenantId, ct);
        return detail is null ? ApplicationResult.NotFound() : ApplicationResult.Ok(detail);
    }
}

public sealed class GetPlatformTenantAuditHandler(IOnboardingReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetPlatformTenantAuditQuery query, CancellationToken ct)
    {
        var audit = await readStore.GetPlatformTenantAuditAsync(query.TenantId, ct);
        return audit is null ? ApplicationResult.NotFound() : ApplicationResult.Ok(audit);
    }
}
