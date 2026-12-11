using Berynx.Domain.Tenancy;

namespace Berynx.Domain.SalesOrders;

/// <summary>Persisted link contract for real documents supplied by later modules.</summary>
public sealed class M06LinkedDocument : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid LinkId { get; set; }
    public Guid SalesOrderId { get; set; }
    public string SourceModule { get; set; } = "";
    public string DocumentType { get; set; } = "";
    public Guid DocumentId { get; set; }
    public string DocumentNumber { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTimeOffset LinkedAt { get; set; }
}
