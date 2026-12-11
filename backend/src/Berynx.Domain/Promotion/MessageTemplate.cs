using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Promotion;

public sealed class M17MessageTemplate : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid TemplateId { get; set; }
    public string Name { get; set; } = "";
    public string Channel { get; set; } = "WhatsApp";
    public string BodyText { get; set; } = "";
    public string? HeaderText { get; set; }
    public string? FooterText { get; set; }
    public string Status { get; set; } = "Draft";
    public string? RejectionReason { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public long Version { get; set; } = 1;
}
