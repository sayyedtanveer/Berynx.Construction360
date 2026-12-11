using Berynx.Domain.Delivery;
using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Delivery;

public sealed class DriverActionConfiguration : IEntityTypeConfiguration<M08DriverAction>
{
    public void Configure(EntityTypeBuilder<M08DriverAction> e)
    {
        e.ToTable("m08_driver_action");
        e.HasKey(x => new { x.TenantId, x.DriverActionId });
        e.Property(x => x.ActionId).HasMaxLength(100);
        e.Property(x => x.ActionType).HasMaxLength(40);
        e.Property(x => x.State).HasMaxLength(24);
        e.Property(x => x.RejectionReason).HasMaxLength(1000);
        e.HasIndex(x => new { x.TenantId, x.ActionId }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.DriverId, x.State, x.DeviceAt });
        e.HasOne<M08Trip>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.TripId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Driver>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.DriverId }).OnDelete(DeleteBehavior.Restrict);
    }
}
