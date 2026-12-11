using Berynx.Domain.Tenancy;

namespace Berynx.Domain.IdentityAccess;

public sealed class M02User : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public Guid? IdentityUserId { get; set; }
    public string? ProviderSubject { get; set; }
    public string? Email { get; set; }
    public string? Mobile { get; set; }
    public string DisplayName { get; set; } = "";
    public string Status { get; set; } = "Invited";
    public Guid? InvitationDeliveryId { get; set; }
    public DateTimeOffset? InviteExpiresAt { get; set; }
    public DateTimeOffset? InvitationDeliveredAt { get; set; }
    public int InvitationAttempts { get; set; }
    public DateTimeOffset InvitationAvailableAt { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public DateTimeOffset? DeactivatedAt { get; set; }
    public long Version { get; set; } = 1;
}
