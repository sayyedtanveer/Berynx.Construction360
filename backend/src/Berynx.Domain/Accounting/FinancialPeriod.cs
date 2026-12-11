using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Accounting;

public sealed class M12FinancialPeriod : ITenantOwned
{
    public Guid TenantId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public bool IsLocked { get; set; }
    public string? LockReason { get; set; }
    public Guid? LockedByUserId { get; set; }
    public DateTimeOffset? LockedAt { get; set; }
}
