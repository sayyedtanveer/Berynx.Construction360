using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Promotion;

public sealed class M17Campaign : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid CampaignId { get; set; }
    public string Name { get; set; } = "";
    public string Status { get; set; } = "Draft";
    public Guid? TemplateId { get; set; }
    public DateTimeOffset? ScheduledAt { get; set; }
    public string Channel { get; set; } = "WhatsApp";
    public int RecipientCount { get; set; }
    public int SentCount { get; set; }
    public int FailedCount { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public long Version { get; set; } = 1;
}
