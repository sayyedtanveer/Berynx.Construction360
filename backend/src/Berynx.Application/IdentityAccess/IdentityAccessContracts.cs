using Berynx.Domain.IdentityAccess;

namespace Berynx.Application.IdentityAccess;

public sealed record SecurityPolicyWrite(bool RequireMfaForTenantAdmins, bool RequireMfaForAccounts, long Version);
public sealed record SecurityPolicyDto(bool RequireMfaForTenantAdmins, bool RequireMfaForAccounts, long Version);

public sealed record RoleGrant(string RoleKey, string ScopeType, Guid? ScopeId);
public sealed record InviteRequest(string? Email, string? Mobile, string DisplayName, RoleGrant[] Roles);
public sealed record UserRolesRequest(RoleGrant[] Roles, long Version);
public sealed record UserDeactivationRequest(long Version, M02TaskReassignment[] Reassignments);
public sealed record ProfileWrite(string DisplayName);

public sealed record UserRoleAssignmentDto(Guid UserId, string RoleKey, string Name, string ScopeType, Guid? ScopeId);
public sealed record UserListItemDto(
    Guid UserId,
    string? Email,
    string? Mobile,
    string DisplayName,
    string Status,
    DateTimeOffset? InviteExpiresAt,
    DateTimeOffset? InvitationDeliveredAt,
    long Version,
    IReadOnlyList<UserRoleAssignmentDto> Roles);

public sealed record ScopeOptionDto(Guid Id, string Name);
public sealed record ScopesDto(IReadOnlyList<ScopeOptionDto> Branches, IReadOnlyList<ScopeOptionDto> Plants);

public sealed record UserContextDto(
    string TenantName,
    string DisplayName,
    string? Email,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<string> ScopeTypes,
    IReadOnlyList<string> Modules,
    string? WorkflowPreferenceKey = null,
    bool GuidedByDefault = false);

public sealed record InviteUserResult(Guid UserId, DateTimeOffset? InviteExpiresAt);
public sealed record UserVersionResult(Guid UserId, long Version);

public sealed record RoleWrite(string Name, string Description, string[] Permissions, long Version);
public sealed record RoleListItemDto(
    Guid RoleId,
    string RoleKey,
    string Name,
    string Description,
    bool IsSystem,
    Guid? ClonedFromRoleId,
    long Version,
    IReadOnlyList<string> PermissionCodes);
public sealed record RolesCatalogDto(
    IReadOnlyList<M02PermissionCatalog> Permissions,
    IReadOnlyList<RoleListItemDto> Roles);
public sealed record RoleVersionResult(Guid RoleId, long Version);

public sealed record RuleLevelWrite(
    int Level,
    Guid? ApproverRoleId,
    Guid? ApproverUserId,
    int SlaMinutes,
    Guid? EscalationRoleId,
    Guid? EscalationUserId);
public sealed record RuleWrite(
    string Name,
    string EntityType,
    decimal? AmountGreaterThan,
    decimal? DiscountPercentGreaterThan,
    decimal? MarginPercentBelow,
    string? CreditStatus,
    bool Enabled,
    RuleLevelWrite[] Levels,
    long Version);
public sealed record ApprovalRuleDto(
    Guid RuleId,
    string Name,
    string EntityType,
    decimal? AmountGreaterThan,
    decimal? DiscountPercentGreaterThan,
    decimal? MarginPercentBelow,
    string? CreditStatus,
    bool Enabled,
    long Version,
    IReadOnlyList<M02ApprovalLevel> Levels);
public sealed record ApprovalRuleVersionResult(Guid RuleId, long Version);

public sealed record OwnApprovalDto(string SourceType, string Status, int CurrentLevel,
    DateTimeOffset CreatedAt, DateTimeOffset DueAt);

public sealed record ApprovalInboxItemDto(
    Guid RequestId,
    string SourceType,
    Guid SourceId,
    Guid RequesterUserId,
    Guid? BranchId,
    string Status,
    int CurrentLevel,
    decimal? Amount,
    decimal? MarginPercent,
    decimal? DiscountPercent,
    string? CreditStatus,
    DateTimeOffset DueAt,
    DateTimeOffset CreatedAt,
    string Snapshot,
    IReadOnlyList<M02ApprovalDecision> History);

public sealed record ApprovalDecisionRequest(string Decision, string? Comment, long Version);
public sealed record ApprovalDecisionResult(string Status, int CurrentLevel, long Version);

public sealed record DelegationRequest(Guid DelegateUserId, DateTimeOffset StartsAt, DateTimeOffset EndsAt);

public sealed record AuthSessionDto(
    string Id,
    string? IpAddress,
    string? Device,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastSeenAt,
    DateTimeOffset ExpiresAt,
    bool Current);

public sealed record UserProfileDto(
    Guid UserId,
    string? Email,
    string? Mobile,
    string DisplayName,
    string Status,
    IReadOnlyList<AuthSessionDto> Sessions);

public sealed record UpdateProfileResult(Guid UserId, string DisplayName, long Version);
