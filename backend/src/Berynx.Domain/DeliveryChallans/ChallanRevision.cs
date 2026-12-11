using Berynx.Domain.Tenancy;

namespace Berynx.Domain.DeliveryChallans;

public sealed class M09ChallanRevision : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid RevisionId { get; set; }
    public Guid ChallanId { get; set; }
    public int RevisionNumber { get; set; }
    public Guid RequestedByUserId { get; set; }
    public Guid? ApprovalRequestId { get; set; }
    public string Reason { get; set; } = "";
    public decimal OriginalQuantity { get; set; }
    public decimal CorrectedQuantity { get; set; }
    public string Status { get; set; } = "Pending approval";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? AppliedAt { get; set; }
}
