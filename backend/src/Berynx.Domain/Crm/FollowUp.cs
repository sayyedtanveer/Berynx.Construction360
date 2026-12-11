using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Crm;

public sealed class M04FollowUp : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid FollowUpId { get; set; }
    public Guid EnquiryId { get; set; }
    public Guid OwnerUserId { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public string Action { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public DateTimeOffset? CompletedAt { get; set; }
    public string? Outcome { get; set; }
    public long Version { get; set; } = 1;
}
