using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class ProductConfiguration : IEntityTypeConfiguration<M03Product>
{
    public void Configure(EntityTypeBuilder<M03Product> e)
    {
        e.ToTable("m03_product");
        e.HasKey(x => new { x.TenantId, x.ProductId });
        e.Property(x => x.Code).HasMaxLength(64);
        e.Property(x => x.Name).HasMaxLength(180);
        e.Property(x => x.Category).HasMaxLength(48);
        e.Property(x => x.HsnCode).HasMaxLength(16);
        e.Property(x => x.BaseUnitCode).HasMaxLength(16);
        e.Property(x => x.CategoryAttributesJson).HasColumnType("jsonb");
        e.Property(x => x.QualityReference).HasMaxLength(500);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        e.HasOne<M03Unit>().WithMany().HasForeignKey(x => new { x.TenantId, x.BaseUnitCode })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
