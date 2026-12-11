namespace Berynx.Domain.IdentityAccess.Policies;

public static class DelegationPolicy
{
    public static void ValidateDelegatedApproval(bool delegateHasApprovalPermission, bool withinDataScope)
    {
        if (!delegateHasApprovalPermission || !withinDataScope)
            throw new UnauthorizedAccessException(
                "Delegation cannot grant approval permission or data scope the delegate does not already hold.");
    }

    public static bool IsDelegationActive(M02Delegation delegation, DateTimeOffset now) =>
        delegation.RevokedAt is null && delegation.StartsAt <= now && now < delegation.EndsAt;
}
