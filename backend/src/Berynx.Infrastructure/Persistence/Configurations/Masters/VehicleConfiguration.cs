using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class VehicleConfiguration : IEntityTypeConfiguration<M03Vehicle>
{
    public void Configure(EntityTypeBuilder<M03Vehicle> e)
    {
        e.ToTable("m03_vehicle", table =>
            table.HasCheckConstraint("ck_m03_vehicle_capacity", "\"Capacity\" > 0"));
        e.HasKey(x => new { x.TenantId, x.VehicleId });
        e.Property(x => x.RegistrationNumber).HasMaxLength(20);
        e.Property(x => x.Type).HasMaxLength(32);
        e.Property(x => x.Capacity).HasPrecision(18, 3);
        e.Property(x => x.CapacityUnitCode).HasMaxLength(16);
        e.Property(x => x.Ownership).HasMaxLength(16);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.RegistrationNumber }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.TransporterPartyId });
    }
}
