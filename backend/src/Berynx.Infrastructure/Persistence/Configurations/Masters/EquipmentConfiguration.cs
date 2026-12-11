using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class EquipmentConfiguration : IEntityTypeConfiguration<M03Equipment>
{
    public void Configure(EntityTypeBuilder<M03Equipment> e)
    {
        e.ToTable("m03_equipment");
        e.HasKey(x => new { x.TenantId, x.EquipmentId });
        e.Property(x => x.Name).HasMaxLength(160);
        e.Property(x => x.EquipmentType).HasMaxLength(48);
        e.Property(x => x.PumpType).HasMaxLength(32);
        e.Property(x => x.Capacity).HasPrecision(18, 3);
        e.Property(x => x.CapacityUnitCode).HasMaxLength(16);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.EquipmentType, x.Name }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.OwnerPartyId });
    }
}
