using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03Party : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid PartyId { get; set; }
    public string LegalName { get; set; } = "";
    public string? TradeName { get; set; }
    public string PartyType { get; set; } = "Business";
    public string? Gstin { get; set; }
    public string? Pan { get; set; }
    public string? CustomerCategory { get; set; }
    public string? City { get; set; }
    public string? StateCode { get; set; }
    public string? BillingAddress { get; set; }
    public string? BillingMode { get; set; }
    public string? CustomerGroup { get; set; }
    public Guid? SalespersonUserId { get; set; }
    public string TagsJson { get; set; } = "[]";
    public decimal CreditLimit { get; set; }
    public int CreditDays { get; set; }
    public Guid? PaymentTermId { get; set; }
    public string CreditPolicy { get; set; } = "Warn";
    public string CreditStatus { get; set; } = "Active";
    public Guid? DefaultPriceListId { get; set; }
    public bool IsMsme { get; set; }
    public string? UdyamNumber { get; set; }
    public string? TdsCategory { get; set; }
    public bool TcsApplicable { get; set; }
    public string? TcsExemptionReference { get; set; }
    public DateOnly? TcsExemptionValidUntil { get; set; }
    public long Version { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
