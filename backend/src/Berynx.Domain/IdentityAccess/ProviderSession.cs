using Berynx.Domain.Tenancy;

namespace Berynx.Domain.IdentityAccess;

public sealed class M02ProviderSession : ITenantOwned
{
    public Guid TenantId { get; set; }
    public string ProviderSessionId { get; set; } = "";
    public Guid UserId { get; set; }
    public string? IpAddress { get; set; }
    public string? Device { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}
