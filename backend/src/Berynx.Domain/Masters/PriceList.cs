using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03PriceList : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid PriceListId { get; set; }
    public string Name { get; set; } = "";
    public Guid? CustomerPartyId { get; set; }
    public string? CustomerGroup { get; set; }
    public bool IsDefault { get; set; }
    public string PriceBasis { get; set; } = "ExPlant";
    public DateOnly ValidFrom { get; set; }
    public DateOnly? ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
}
