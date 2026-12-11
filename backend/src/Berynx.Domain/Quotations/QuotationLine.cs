using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Quotations;

public sealed class M05QuotationLine : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid LineId { get; set; }
    public Guid QuotationId { get; set; }
    public Guid ProductId { get; set; }
    public string Description { get; set; } = "";
    public decimal Quantity { get; set; }
    public string UnitCode { get; set; } = "";
    public decimal Rate { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal GstPercent { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal CgstAmount { get; set; }
    public decimal SgstAmount { get; set; }
    public decimal IgstAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Total { get; set; }
    public Guid? PriceListId { get; set; }
    public string RateSource { get; set; } = "";
    public string? RmcGrade { get; set; }
    public string? RmcSlumpBand { get; set; }
    public string? RmcAdmixtureCode { get; set; }
    public string? RmcPumpType { get; set; }
    public string TaxSnapshotJson { get; set; } = "{}";
    public string TaxTreatmentSnapshotJson { get; set; } = "{}";
    public string? MaterialCostEstimateJson { get; set; }
}
