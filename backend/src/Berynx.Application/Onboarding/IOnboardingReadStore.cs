namespace Berynx.Application.Onboarding;

public interface IOnboardingReadStore
{
    Task<string[]> GetUserPermissionsAsync(Guid userId, CancellationToken ct);
    Task<object> ListTenantsAsync(int? page, CancellationToken ct);
    Task<object> GetTenantViewAsync(CancellationToken ct);
    Task<object> GetTenantUsageAsync(CancellationToken ct);
    Task<object> GetOpeningBalancesAsync(CancellationToken ct);
    Task<TenantAccessSnapshot> GetTenantAccessSnapshotAsync(CancellationToken ct);
    Task<object> ListPlansAsync(CancellationToken ct);
    Task<object> ListModulesAsync(CancellationToken ct);
    Task<object?> GetPlatformTenantDetailAsync(Guid tenantId, CancellationToken ct);
    Task<object?> GetPlatformTenantAuditAsync(Guid tenantId, CancellationToken ct);
}

public sealed record TenantAccessSnapshot(long Version, string Status);
