using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Invoicing;

public sealed class M10InvoiceCharge : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid InvoiceChargeId { get; set; }
    public Guid InvoiceId { get; set; }
    public Guid? SourceTripId { get; set; }
    public Guid? SourceOrderChargeId { get; set; }
    public Guid? ChargeTypeId { get; set; }
    public string ChargeCode { get; set; } = "";
    public string Description { get; set; } = "";
    public string SacCode { get; set; } = "";
    public decimal TaxableAmount { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal CgstAmount { get; set; }
    public decimal SgstAmount { get; set; }
    public decimal IgstAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public bool IsWaived { get; set; }
    public string? WaiverReason { get; set; }
    public string? OverrideReason { get; set; }
    public string TaxSnapshotJson { get; set; } = "{}";
}
