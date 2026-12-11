using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Accounting;

public sealed class M12Voucher : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid VoucherId { get; set; }
    public Guid BranchId { get; set; }
    public string Number { get; set; } = "";
    public string VoucherType { get; set; } = "";
    public string Status { get; set; } = "Posted";
    public DateOnly VoucherDate { get; set; }
    public string SourceModule { get; set; } = "";
    public Guid? SourceEntityId { get; set; }
    public string IdempotencyKey { get; set; } = "";
    public string Narration { get; set; } = "";
    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }
    public Guid? ReversalOfVoucherId { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PostedAt { get; set; }
}
