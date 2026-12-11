using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03Contact : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ContactId { get; set; }
    public Guid PartyId { get; set; }
    public Guid? SiteId { get; set; }
    public string Name { get; set; } = "";
    public string Role { get; set; } = "";
    public string? Email { get; set; }
    public string? Mobile { get; set; }
    public bool EmailConsent { get; set; }
    public bool SmsConsent { get; set; }
    public bool WhatsAppConsent { get; set; }
    public string? ConsentSource { get; set; }
    public DateTimeOffset? ConsentUpdatedAt { get; set; }
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
}
