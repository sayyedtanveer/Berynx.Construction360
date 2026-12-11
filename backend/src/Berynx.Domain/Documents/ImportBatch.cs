using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Documents;

public sealed class M18ImportBatch : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid BatchId { get; set; }
    public string ImportType { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public int RowCount { get; set; }
    public int SuccessCount { get; set; }
    public int ErrorCount { get; set; }
    public string? ErrorSummaryJson { get; set; }
    public bool IsDryRun { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UndoDeadline { get; set; }
    public DateTimeOffset? UndoneAt { get; set; }
    public Guid? UndoneByUserId { get; set; }
    public long Version { get; set; } = 1;
}
