using Berynx.Domain.IdentityAccess;

namespace Berynx.Application.Tenancy;

public interface ITenantModuleAccess
{
    Task<M02User> CurrentUser(CancellationToken cancellationToken = default);
    Task Require(string moduleCode, string permissionCode, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<(string ScopeType, Guid? ScopeId)>> Scopes(
        Guid userId, string permissionCode, CancellationToken cancellationToken = default);
    Task<bool> CanAccess(
        string moduleCode, Guid userId, string permissionCode, Guid? branchId, Guid? plantId,
        Guid? ownerId, CancellationToken cancellationToken = default, bool write = true);
    Task RequireModule(string moduleCode, bool write = false, CancellationToken cancellationToken = default);
}
