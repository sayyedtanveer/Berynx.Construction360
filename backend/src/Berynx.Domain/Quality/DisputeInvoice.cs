using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Quality;

public sealed class M19DisputeInvoice : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid DisputeId { get; set; }
    public Guid InvoiceId { get; set; }
}
