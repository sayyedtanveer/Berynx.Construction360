using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Accounting;

public sealed class M12VoucherLine : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid VoucherLineId { get; set; }
    public Guid VoucherId { get; set; }
    public string LedgerCode { get; set; } = "";
    public Guid? PartyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid? SalesOrderId { get; set; }
    public Guid? TripId { get; set; }
    public string Narration { get; set; } = "";
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
}
