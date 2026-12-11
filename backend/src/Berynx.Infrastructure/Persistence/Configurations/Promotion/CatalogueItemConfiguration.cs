using Berynx.Domain.Masters;
using Berynx.Domain.Promotion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Promotion;

public sealed class CatalogueItemConfiguration : IEntityTypeConfiguration<M17CatalogueItem>
{
    public void Configure(EntityTypeBuilder<M17CatalogueItem> e)
    {
        e.ToTable("m17_catalogue_item", table =>
            table.HasCheckConstraint("CK_m17_catalogue_price", "\"IndicativePrice\" IS NULL OR \"IndicativePrice\" >= 0"));
        e.HasKey(x => new { x.TenantId, x.CatalogueItemId });
        e.Property(x => x.Description).HasMaxLength(2000);
        e.Property(x => x.ImageReference).HasMaxLength(500);
        e.Property(x => x.KeySpecs).HasMaxLength(2000);
        e.HasIndex(x => new { x.TenantId, x.ProductId }).IsUnique();
        e.HasOne<M03Product>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
    }
}
