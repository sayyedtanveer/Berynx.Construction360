using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03UnitConversion : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ConversionId { get; set; }
    public string FromUnitCode { get; set; } = "";
    public string ToUnitCode { get; set; } = "";
    public decimal ToUnitsPerFromUnit { get; set; }
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
}
