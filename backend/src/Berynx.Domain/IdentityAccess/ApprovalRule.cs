using Berynx.Domain.Tenancy;

namespace Berynx.Domain.IdentityAccess;

public sealed class M02ApprovalRule : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid RuleId { get; set; }
    public string Name { get; set; } = "";
    public string EntityType { get; set; } = "";
    public decimal? AmountGreaterThan { get; set; }
    public decimal? DiscountPercentGreaterThan { get; set; }
    public decimal? MarginPercentBelow { get; set; }
    public string? CreditStatus { get; set; }
    public bool Enabled { get; set; } = true;
    public long Version { get; set; } = 1;
}
