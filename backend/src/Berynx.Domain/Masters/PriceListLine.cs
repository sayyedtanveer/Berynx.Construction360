using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03PriceListLine : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid PriceListLineId { get; set; }
    public Guid PriceListId { get; set; }
    public Guid ProductId { get; set; }
    public decimal Rate { get; set; }
    public decimal? MinimumRate { get; set; }
    public decimal? MinimumMarginPercent { get; set; }
    public long Version { get; set; } = 1;
}
