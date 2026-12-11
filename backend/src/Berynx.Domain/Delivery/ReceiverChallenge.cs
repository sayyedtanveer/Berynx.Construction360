using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Delivery;

public sealed class M08ReceiverChallenge : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ChallengeId { get; set; }
    public Guid TripId { get; set; }
    public string DestinationMobileProtected { get; set; } = "";
    public string CodeHash { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public int ResendCount { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
    public int FailedAttempts { get; set; }
}
