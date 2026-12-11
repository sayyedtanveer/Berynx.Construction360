using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Crm;

public sealed class M04EnquiryLine : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid LineId { get; set; }
    public Guid EnquiryId { get; set; }
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public string UnitCode { get; set; } = "";
    public string? RmcGrade { get; set; }
    public string? RmcSlumpBand { get; set; }
    public string? RmcAdmixtureCode { get; set; }
    public string? RmcPumpType { get; set; }
}
