using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Procurement;

public sealed class M07NumberCounter : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public string DocumentCode { get; set; } = "";
    public int FinancialYearStart { get; set; }
    public long NextNumber { get; set; } = 1;
}
