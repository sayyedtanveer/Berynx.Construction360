using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Quality;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Quality;

public sealed class QualityEventConfiguration : IEntityTypeConfiguration<M19QualityEvent>
{
    public void Configure(EntityTypeBuilder<M19QualityEvent> e)
    {
        e.ToTable("m19_quality_event");
        e.HasKey(x => new { x.TenantId, x.EventId });
        e.Property(x => x.EntityType).HasMaxLength(24);
        e.Property(x => x.EventType).HasMaxLength(48);
        e.Property(x => x.DetailJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.EntityType, x.EntityId, x.OccurredAt });
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.ActorUserId }).OnDelete(DeleteBehavior.Restrict);
    }
}
