using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03PaymentTerm : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid PaymentTermId { get; set; }
    public string Name { get; set; } = "";
    public int DueDays { get; set; }
    public string? LedgerCode { get; set; }
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
}
