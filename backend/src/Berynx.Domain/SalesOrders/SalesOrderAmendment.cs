using Berynx.Domain.Tenancy;

namespace Berynx.Domain.SalesOrders;

public sealed class M06Amendment : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid AmendmentId { get; set; }
    public Guid SalesOrderId { get; set; }
    public int RevisionNumber { get; set; }
    public string Reason { get; set; } = "";
    public string BeforeSnapshotJson { get; set; } = "{}";
    public string ProposedSnapshotJson { get; set; } = "{}";
    public string Status { get; set; } = "Pending approval";
    public Guid? ApprovalRequestId { get; set; }
    public Guid RequestedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
