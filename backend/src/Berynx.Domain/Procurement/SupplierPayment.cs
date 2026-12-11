using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Procurement;

public sealed class M07SupplierPayment : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid SupplierPaymentId { get; set; }
    public string Number { get; set; } = "";
    public Guid SupplierPartyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? RecordedByUserId { get; set; }
    public DateOnly PaymentDate { get; set; }
    public string PaymentMode { get; set; } = "";
    public string? ReferenceNumber { get; set; }
    public Guid? DepositAccountId { get; set; }
    public decimal GrossAmount { get; set; }
    public decimal TdsAmount { get; set; }
    public decimal BankCharges { get; set; }
    public decimal NetBankAmount { get; set; }
    public string Status { get; set; } = "Draft";
    public Guid? JournalId { get; set; }
    public Guid? ReversalJournalId { get; set; }
    public string? SubmissionFingerprint { get; set; }
    public string? ReferenceKey { get; set; }
    public string? WithholdingSnapshotJson { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PostedAt { get; set; }
    public long Version { get; set; } = 1;
}
