using Berynx.Domain.IdentityAccess.Policies;

namespace Berynx.Domain.IdentityAccess;

public static class M02Rules
{
    public static string[] Actions => PermissionScopePolicy.Actions;

    public static void ValidatePermission(string permissionCode) =>
        PermissionScopePolicy.ValidatePermission(permissionCode);

    public static void ValidateScope(string scopeType, Guid? scopeId) =>
        PermissionScopePolicy.ValidateScope(scopeType, scopeId);

    public static void ValidateInvitation(string? email, string? mobile, string[] roleKeys) =>
        PermissionScopePolicy.ValidateInvitation(email, mobile, roleKeys);

    public static bool Matches(M02ApprovalRule rule, decimal amount, decimal? discount,
        decimal? margin, string? creditStatus) =>
        ApprovalRulePolicy.Matches(rule, amount, discount, margin, creditStatus);

    public static void ValidateDecision(Guid requester, Guid actor, string decision, string? comment) =>
        ApprovalRulePolicy.ValidateDecision(requester, actor, decision, comment);

    public static void ValidateDelegatedApproval(bool delegateHasApprovalPermission, bool withinDataScope) =>
        DelegationPolicy.ValidateDelegatedApproval(delegateHasApprovalPermission, withinDataScope);

    public static bool IsDelegationActive(M02Delegation delegation, DateTimeOffset now) =>
        DelegationPolicy.IsDelegationActive(delegation, now);

    public static DateTimeOffset InvitationExpiry(DateTimeOffset sentAt) =>
        PermissionScopePolicy.InvitationExpiry(sentAt);
}
