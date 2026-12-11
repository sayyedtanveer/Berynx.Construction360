using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Crm;

public sealed class M04SlaAlert : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid EnquiryId { get; set; }
    public DateTimeOffset AlertedAt { get; set; }
}
