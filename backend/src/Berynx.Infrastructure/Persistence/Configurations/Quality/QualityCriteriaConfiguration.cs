using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Quality;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Quality;

public sealed class QualityCriteriaConfiguration : IEntityTypeConfiguration<M19QualityCriteria>
{
    public void Configure(EntityTypeBuilder<M19QualityCriteria> e)
    {
        e.ToTable("m19_quality_criteria", table =>
        {
            table.HasCheckConstraint("CK_m19_criteria_age", "\"TestAgeDays\" BETWEEN 1 AND 365");
            table.HasCheckConstraint("CK_m19_criteria_strength", "\"MinimumStrengthMpa\" > 0");
            table.HasCheckConstraint("CK_m19_criteria_effective", "\"EffectiveUntil\" IS NULL OR \"EffectiveUntil\" >= \"EffectiveFrom\"");
        });
        e.HasKey(x => new { x.TenantId, x.CriteriaId });
        e.Property(x => x.MaterialType).HasMaxLength(24);
        e.Property(x => x.Grade).HasMaxLength(80);
        e.Property(x => x.MinimumStrengthMpa).HasPrecision(9, 2);
        e.Property(x => x.StandardReference).HasMaxLength(240);
        e.Property(x => x.ChangeReason).HasMaxLength(500);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.MaterialType, x.Grade, x.TestAgeDays, x.EffectiveFrom }).IsUnique();
        // site/project scope index
        e.HasIndex(x => new { x.TenantId, x.SiteId, x.ProjectId });
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.CreatedByUserId }).OnDelete(DeleteBehavior.Restrict);
    }
}
