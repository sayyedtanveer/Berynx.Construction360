using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03ImportBatch : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid BatchId { get; set; }
    public string EntityType { get; set; } = "";
    public string Status { get; set; } = "Preview";
    public string SnapshotJson { get; set; } = "[]";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
    public DateTimeOffset? UndoneAt { get; set; }
    public long Version { get; set; } = 1;
}
