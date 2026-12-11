using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Promotion;

public sealed class M17CampaignRecipient : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid RecipientId { get; set; }
    public Guid CampaignId { get; set; }
    public Guid? CustomerId { get; set; }
    public string ContactName { get; set; } = "";
    public string ContactPhone { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public string? FailureReason { get; set; }
    public DateTimeOffset? SentAt { get; set; }
}
