using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03CategoryTaxOverride : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid OverrideId { get; set; }
    public Guid ProductId { get; set; }
    public string CustomerCategory { get; set; } = "";
    public decimal RatePercent { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string Reason { get; set; } = "";
    public bool IsApproved { get; set; }
    public string ApprovedBy { get; set; } = "";
    public DateTimeOffset? ApprovedAt { get; set; }
}
