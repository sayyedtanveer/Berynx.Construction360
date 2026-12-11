using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class DriverConfiguration : IEntityTypeConfiguration<M03Driver>
{
    public void Configure(EntityTypeBuilder<M03Driver> e)
    {
        e.ToTable("m03_driver");
        e.HasKey(x => new { x.TenantId, x.DriverId });
        e.Property(x => x.Name).HasMaxLength(150);
        e.Property(x => x.Mobile).HasMaxLength(20);
        e.Property(x => x.LicenceNumber).HasMaxLength(40);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.LicenceNumber }).IsUnique();
        e.HasOne<M03Vehicle>().WithMany().HasForeignKey(x => new { x.TenantId, x.VehicleId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
