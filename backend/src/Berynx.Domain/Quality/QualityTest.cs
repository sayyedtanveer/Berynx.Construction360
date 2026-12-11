using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Quality;

/// <summary>Scheduled test and immutable acceptance snapshot; no threshold is inferred when absent.</summary>
public sealed class M19QualityTest : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid TestId { get; set; }
    public Guid SampleId { get; set; }
    public int TestAgeDays { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public decimal? MinimumStrengthMpaSnapshot { get; set; }
    public string AcceptanceReferenceSnapshot { get; set; } = "";
    public string Status { get; set; } = "Scheduled";
    public decimal? StrengthMpa { get; set; }
    public string Outcome { get; set; } = "Pending";
    public DateTimeOffset? TestedAt { get; set; }
    public Guid? ReportDocumentId { get; set; }
    public Guid? RecordedByUserId { get; set; }
    public string ResultReason { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public long Version { get; set; } = 1;
}
