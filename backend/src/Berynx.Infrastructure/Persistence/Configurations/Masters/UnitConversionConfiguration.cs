using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class UnitConversionConfiguration : IEntityTypeConfiguration<M03UnitConversion>
{
    public void Configure(EntityTypeBuilder<M03UnitConversion> e)
    {
        e.ToTable("m03_unit_conversion", table =>
        {
            table.HasCheckConstraint("ck_m03_unit_conversion_positive", "\"ToUnitsPerFromUnit\" > 0");
            table.HasCheckConstraint("ck_m03_unit_conversion_canonical", "\"FromUnitCode\" < \"ToUnitCode\"");
        });
        e.HasKey(x => new { x.TenantId, x.ConversionId });
        e.Property(x => x.FromUnitCode).HasMaxLength(16);
        e.Property(x => x.ToUnitCode).HasMaxLength(16);
        e.Property(x => x.ToUnitsPerFromUnit).HasPrecision(18, 9);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.FromUnitCode, x.ToUnitCode }).IsUnique();
        e.HasOne<M03Unit>().WithMany().HasForeignKey(x => new { x.TenantId, x.FromUnitCode })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Unit>().WithMany().HasForeignKey(x => new { x.TenantId, x.ToUnitCode })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
