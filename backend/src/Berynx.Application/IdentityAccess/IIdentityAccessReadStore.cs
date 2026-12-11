using Berynx.Domain.IdentityAccess;

namespace Berynx.Application.IdentityAccess;

public interface IIdentityAccessReadStore
{
    Task<SecurityPolicyDto> GetSecurityPolicy(Guid tenantId, CancellationToken ct);
    Task<IReadOnlyList<UserListItemDto>> GetUsers(CancellationToken ct);
    Task<ScopesDto> GetScopes(Guid tenantId, CancellationToken ct);
    Task<UserContextDto> GetUserContext(Guid tenantId, M02User current, CancellationToken ct);
    Task<bool> UserExists(Guid userId, CancellationToken ct);
    Task<RolesCatalogDto> GetRoles(CancellationToken ct);
    Task<IReadOnlyList<ApprovalRuleDto>> GetApprovalRules(bool canViewCost, CancellationToken ct);
    Task<IReadOnlyList<ApprovalInboxItemDto>> GetApprovalInbox(M02User current, CancellationToken ct);
    Task<OwnApprovalDto?> GetOwnApproval(Guid userId, Guid requestId, CancellationToken ct);
    Task<IReadOnlyList<M02Notification>> GetNotifications(Guid userId, CancellationToken ct);
    Task<IReadOnlyList<M02Delegation>> GetDelegations(Guid userId, CancellationToken ct);
    Task<IReadOnlyList<M02AuditEvent>> GetAuditEvents(
        Guid? userId,
        string? entity,
        string? action,
        DateTimeOffset? from,
        DateTimeOffset? to,
        bool canViewCost,
        int maxRows,
        CancellationToken ct);
    Task<UserProfileDto> GetProfile(M02User user, Guid currentSessionId, CancellationToken ct);
    Task<IReadOnlyList<AuthSessionDto>> GetActiveSessions(Guid userId, Guid currentSessionId, int idleMinutes, CancellationToken ct);
}
