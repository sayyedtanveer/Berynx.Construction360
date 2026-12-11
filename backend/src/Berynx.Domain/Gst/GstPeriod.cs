using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Gst;

public sealed class M13GstPeriod : ITenantOwned
{
    public Guid TenantId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public string Status { get; set; } = "Open";
    public DateTimeOffset? FiledAt { get; set; }
    public Guid? FiledByUserId { get; set; }
    public string ExternalAcknowledgement { get; set; } = "";
    public string FilingSnapshotJson { get; set; } = "{}";
}
