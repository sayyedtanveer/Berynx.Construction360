using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Accounting;

public sealed class M12VoucherNumberCounter : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public string VoucherType { get; set; } = "";
    public int CalendarYear { get; set; }
    public long NextNumber { get; set; } = 1;
}
