using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03ChargeType : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ChargeTypeId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? LedgerCode { get; set; }
    public string? HsnCode { get; set; }
    public decimal? DefaultSurchargeRate { get; set; }
    public decimal? DefaultTaxRatePercent { get; set; }
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
}
