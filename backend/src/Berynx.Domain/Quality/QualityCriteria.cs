using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Quality;

public sealed class M19QualityCriteria : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid CriteriaId { get; set; }
    public string MaterialType { get; set; } = "";
    public string Grade { get; set; } = "";
    public int TestAgeDays { get; set; }
    public decimal MinimumStrengthMpa { get; set; }
    public string StandardReference { get; set; } = "";
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveUntil { get; set; }
    public string ChangeReason { get; set; } = "";
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public bool IsActive { get; set; } = true;
    // Site/project-specific scoping (BR-M19-site-criteria)
    public Guid? SiteId { get; set; }
    public Guid? ProjectId { get; set; }
    public long Version { get; set; } = 1;
}
