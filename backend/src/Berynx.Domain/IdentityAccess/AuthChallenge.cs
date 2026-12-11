namespace Berynx.Domain.IdentityAccess;

public sealed class M02AuthChallenge
{
    public Guid ChallengeId { get; set; }
    public Guid IdentityUserId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? MembershipUserId { get; set; }
    public string Purpose { get; set; } = "";
    public string TokenHash { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
    public int FailedAttempts { get; set; }
}
