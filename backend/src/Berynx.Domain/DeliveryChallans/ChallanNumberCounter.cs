using Berynx.Domain.Tenancy;

namespace Berynx.Domain.DeliveryChallans;

public sealed class M09ChallanNumberCounter : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public string DocumentCode { get; set; } = "DeliveryChallan";
    public int FinancialYearStart { get; set; }
    public long NextNumber { get; set; } = 1;
}
