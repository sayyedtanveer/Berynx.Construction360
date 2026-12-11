namespace Berynx.Application.Tenancy;

public interface ITenantEntitlementService
{
    Task<IReadOnlyList<string>> EnabledModules(CancellationToken cancellationToken = default);
    Task EnsureInviteCapacity(CancellationToken cancellationToken = default);
    Task RequirePublicModule(Guid tenantId, string moduleCode, bool write = false, CancellationToken cancellationToken = default);
}
