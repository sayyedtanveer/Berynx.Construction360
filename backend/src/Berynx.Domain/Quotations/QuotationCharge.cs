using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Quotations;

public sealed class M05QuotationCharge : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ChargeId { get; set; }
    public Guid QuotationId { get; set; }
    public Guid? ChargeTypeId { get; set; }
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }
    public decimal TaxRatePercent { get; set; }
    public decimal CgstAmount { get; set; }
    public decimal SgstAmount { get; set; }
    public decimal IgstAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Total { get; set; }
    public string TaxTreatmentSnapshotJson { get; set; } = "{}";
}
