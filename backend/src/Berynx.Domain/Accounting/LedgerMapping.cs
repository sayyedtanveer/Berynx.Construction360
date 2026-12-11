using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Accounting;

public sealed class M12LedgerMapping : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid MappingId { get; set; }
    public string MappingCode { get; set; } = "";
    public Guid BranchId { get; set; }
    public string Gstin { get; set; } = "";
    public string LedgerCode { get; set; } = "";
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public long Version { get; set; } = 1;
}
