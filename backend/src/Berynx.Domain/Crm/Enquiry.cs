using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Crm;

public sealed class M04Enquiry : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid EnquiryId { get; set; }
    public string Number { get; set; } = "";
    public string Source { get; set; } = "";
    public Guid? ContactId { get; set; }
    public Guid? CustomerPartyId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? LinkedSalesOrderId { get; set; }
    public Guid OwnerUserId { get; set; }
    public string Status { get; set; } = "New";
    public string Priority { get; set; } = "Normal";
    public DateOnly? RequiredBy { get; set; }
    public decimal? ExpectedValue { get; set; }
    public DateTimeOffset? NextActionAt { get; set; }
    public DateTimeOffset FirstResponseDueAt { get; set; }
    public DateTimeOffset? FirstRespondedAt { get; set; }
    public string? LostReason { get; set; }
    public string Notes { get; set; } = "";
    public string IdempotencyKey { get; set; } = "";
    public long Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
