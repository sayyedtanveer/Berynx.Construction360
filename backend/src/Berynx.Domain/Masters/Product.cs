using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03Product : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ProductId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string HsnCode { get; set; } = "";
    public string BaseUnitCode { get; set; } = "";
    public string CategoryAttributesJson { get; set; } = "{}";
    public string QualityReference { get; set; } = "";
    public bool Traceable { get; set; }
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
    public DateTimeOffset UpdatedAt { get; set; }
}
