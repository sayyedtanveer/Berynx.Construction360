using Berynx.Domain.Documents;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Quality;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Quality;

public sealed class QualityTestConfiguration : IEntityTypeConfiguration<M19QualityTest>
{
    public void Configure(EntityTypeBuilder<M19QualityTest> e)
    {
        e.ToTable("m19_quality_test", table =>
        {
            table.HasCheckConstraint("CK_m19_test_age", "\"TestAgeDays\" BETWEEN 1 AND 365");
            table.HasCheckConstraint("CK_m19_test_strength", "\"StrengthMpa\" IS NULL OR \"StrengthMpa\" >= 0");
        });
        e.HasKey(x => new { x.TenantId, x.TestId });
        e.Property(x => x.MinimumStrengthMpaSnapshot).HasPrecision(9, 2);
        e.Property(x => x.StrengthMpa).HasPrecision(9, 2);
        e.Property(x => x.AcceptanceReferenceSnapshot).HasMaxLength(240);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.Outcome).HasMaxLength(24);
        e.Property(x => x.ResultReason).HasMaxLength(500);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.SampleId, x.TestAgeDays }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.Status, x.DueAt });
        e.HasOne<M19QualitySample>().WithMany().HasForeignKey(x => new { x.TenantId, x.SampleId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M18Document>().WithMany().HasForeignKey(x => new { x.TenantId, x.ReportDocumentId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.RecordedByUserId }).OnDelete(DeleteBehavior.Restrict);
    }
}
