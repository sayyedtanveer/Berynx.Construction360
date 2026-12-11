using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Quality;

public sealed class M19DisputeEvidence : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid EvidenceId { get; set; }
    public Guid DisputeId { get; set; }
    public Guid DocumentId { get; set; }
    public Guid AddedByUserId { get; set; }
    public DateTimeOffset AddedAt { get; set; }
}
