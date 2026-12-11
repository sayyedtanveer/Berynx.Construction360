using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class PlantConfiguration : IEntityTypeConfiguration<M03Plant>
{
    public void Configure(EntityTypeBuilder<M03Plant> e)
    {
        e.ToTable("m03_plant");
        e.HasKey(x => new { x.TenantId, x.PlantId });
        e.Property(x => x.Name).HasMaxLength(160);
        e.Property(x => x.CapacityPerHour).HasPrecision(18, 3);
        e.Property(x => x.GradesJson).HasColumnType("jsonb");
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, PartyId = x.SupplierPartyId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.TenantId, x.SupplierPartyId, x.Name }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.BranchId });
    }
}
