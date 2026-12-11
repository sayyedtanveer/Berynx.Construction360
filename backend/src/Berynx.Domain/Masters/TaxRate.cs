using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03TaxRate : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid TaxRateId { get; set; }
    public string HsnCode { get; set; } = "";
    public decimal RatePercent { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string Reason { get; set; } = "";
    public bool IsApproved { get; set; }
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
}
