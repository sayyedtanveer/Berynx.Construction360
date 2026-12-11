using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03PartyMerge : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid MergeId { get; set; }
    public Guid SourcePartyId { get; set; }
    public Guid SurvivorPartyId { get; set; }
    public string Reason { get; set; } = "";
    public string MergedBy { get; set; } = "";
    public DateTimeOffset MergedAt { get; set; }
}
