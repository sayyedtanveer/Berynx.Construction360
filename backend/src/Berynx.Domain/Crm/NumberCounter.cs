using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Crm;

public sealed class M04NumberCounter : ITenantOwned
{
    public Guid TenantId { get; set; }
    public string DocumentCode { get; set; } = "";
    public int CalendarYear { get; set; }
    public long NextNumber { get; set; }
}
