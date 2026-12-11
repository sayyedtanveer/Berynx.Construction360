using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Quotations;

public sealed class M05QuotationLink : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid LinkId { get; set; }
    public Guid QuotationId { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}
