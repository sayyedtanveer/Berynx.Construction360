using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class CategoryTaxOverrideConfiguration : IEntityTypeConfiguration<M03CategoryTaxOverride>
{
    public void Configure(EntityTypeBuilder<M03CategoryTaxOverride> e)
    {
        e.ToTable("m03_category_tax_override", table =>
        {
            table.HasCheckConstraint("ck_m03_category_tax_override_range", "\"RatePercent\" >= 0 AND \"RatePercent\" <= 100");
            table.HasCheckConstraint("ck_m03_category_tax_override_dates", "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" >= \"EffectiveFrom\"");
            table.HasCheckConstraint("ck_m03_category_tax_override_reason", "length(trim(\"Reason\")) > 0");
        });
        e.HasKey(x => new { x.TenantId, x.OverrideId });
        e.Property(x => x.CustomerCategory).HasMaxLength(80);
        e.Property(x => x.RatePercent).HasPrecision(7, 4);
        e.Property(x => x.Reason).HasMaxLength(500);
        e.Property(x => x.ApprovedBy).HasMaxLength(200);
        e.HasOne<M03Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.TenantId, x.ProductId, x.CustomerCategory, x.EffectiveFrom }).IsUnique();
    }
}
