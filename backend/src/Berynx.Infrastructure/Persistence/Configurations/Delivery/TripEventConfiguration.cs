using Berynx.Domain.Delivery;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Delivery;

public sealed class TripEventConfiguration : IEntityTypeConfiguration<M08TripEvent>
{
    public void Configure(EntityTypeBuilder<M08TripEvent> e)
    {
        e.ToTable("m08_trip_event");
        e.HasKey(x => new { x.TenantId, x.EventId });
        e.Property(x => x.EventType).HasMaxLength(40);
        e.Property(x => x.FromStatus).HasMaxLength(24);
        e.Property(x => x.ToStatus).HasMaxLength(24);
        e.Property(x => x.DetailJson).HasColumnType("jsonb");
        e.Property(x => x.ActionId).HasMaxLength(100);
        e.HasIndex(x => new { x.TenantId, x.TripId, x.ReceivedAt });
        e.HasIndex(x => new { x.TenantId, x.ActionId }).IsUnique();
        e.HasOne<M08Trip>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.TripId }).OnDelete(DeleteBehavior.Restrict);
    }
}
