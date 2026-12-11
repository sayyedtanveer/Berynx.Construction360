using Berynx.Application.Common;
using Berynx.Domain.IdentityAccess;

namespace Berynx.Application.IdentityAccess;

public interface IIdentityAccessWriteStore
{
    Task<ApplicationResult> UpdateSecurityPolicy(
        Guid tenantId, M02User actor, SecurityPolicyWrite request, CancellationToken ct);
    Task<InviteUserResult> InviteUser(
        Guid tenantId, M02User actor, InviteRequest request, CancellationToken ct);
    Task ResendInvitation(Guid tenantId, M02User actor, Guid userId, CancellationToken ct);
    Task<UserVersionResult> UpdateUserRoles(
        Guid tenantId, M02User actor, Guid userId, UserRolesRequest request, CancellationToken ct);
    Task RevokeInvitation(Guid tenantId, M02User actor, Guid userId, CancellationToken ct);
    Task DeactivateUser(
        Guid tenantId, M02User actor, Guid userId, UserDeactivationRequest request, CancellationToken ct);
    Task ActivateUser(Guid tenantId, M02User actor, Guid userId, CancellationToken ct);
    Task<RoleVersionResult> CreateRole(
        Guid tenantId, M02User actor, RoleWrite request, CancellationToken ct);
    Task<RoleVersionResult> CloneRole(
        Guid tenantId, M02User actor, Guid sourceRoleId, RoleWrite request, CancellationToken ct);
    Task<RoleVersionResult> UpdateRole(
        Guid tenantId, M02User actor, Guid roleId, RoleWrite request, CancellationToken ct);
    Task DeleteRole(Guid tenantId, M02User actor, Guid roleId, long version, CancellationToken ct);
    Task<ApprovalRuleVersionResult> CreateApprovalRule(
        Guid tenantId, M02User actor, RuleWrite request, bool canViewCost, CancellationToken ct);
    Task<ApprovalRuleVersionResult> UpdateApprovalRule(
        Guid tenantId, M02User actor, Guid ruleId, RuleWrite request, bool canViewCost, CancellationToken ct);
    Task DeleteApprovalRule(Guid tenantId, M02User actor, Guid ruleId, long version, CancellationToken ct);
    Task MarkNotificationRead(Guid userId, Guid notificationId, CancellationToken ct);
    Task<ApprovalDecisionResult> DecideApproval(
        Guid tenantId, M02User actor, Guid approvalId, ApprovalDecisionRequest request, CancellationToken ct);
    Task<M02Delegation> CreateDelegation(
        Guid tenantId, M02User actor, DelegationRequest request, CancellationToken ct);
    Task RevokeDelegation(Guid tenantId, M02User actor, Guid delegationId, CancellationToken ct);
    Task<UpdateProfileResult> UpdateProfile(
        Guid tenantId, M02User actor, ProfileWrite request, CancellationToken ct);
    Task RecordMfaAudit(Guid tenantId, M02User actor, string action, CancellationToken ct);
}
