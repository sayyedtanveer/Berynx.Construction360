using Berynx.Domain.Tenancy;

namespace Berynx.Domain.IdentityAccess;

public sealed class M02ApprovalRequest : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid RequestId { get; set; }
    public Guid RuleId { get; set; }
    public string SourceType { get; set; } = "";
    public Guid SourceId { get; set; }
    public Guid RequesterUserId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? PlantId { get; set; }
    public Guid? OwnerUserId { get; set; }
    public string Status { get; set; } = "Pending";
    public int CurrentLevel { get; set; } = 1;
    public decimal Amount { get; set; }
    public decimal? DiscountPercent { get; set; }
    public decimal? MarginPercent { get; set; }
    public string? CreditStatus { get; set; }
    public string Snapshot { get; set; } = "{}";
    public DateTimeOffset DueAt { get; set; }
    public DateTimeOffset? EscalatedAt { get; set; }
    public long Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
}
