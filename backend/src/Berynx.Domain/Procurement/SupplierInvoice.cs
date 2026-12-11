using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Procurement;

public sealed class M07SupplierInvoice : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid SupplierInvoiceId { get; set; }
    public string Number { get; set; } = "";
    public Guid SupplierPartyId { get; set; }
    public string SupplierInvoiceNumber { get; set; } = "";
    public DateOnly InvoiceDate { get; set; }
    public DateOnly DueDate { get; set; }
    public Guid? PurchaseOrderId { get; set; }
    public string Status { get; set; } = "Draft";
    public decimal Subtotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal Total { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal TdsWithheld { get; set; }
    public string? AttachmentReference { get; set; }
    public string? Notes { get; set; }
    public Guid? JournalId { get; set; }
    public Guid? ApprovalRequestId { get; set; }
    public Guid? RecordedByUserId { get; set; }
    public string? SubmissionFingerprint { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PostedAt { get; set; }
    public long Version { get; set; } = 1;
}
