using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class PriceListLineConfiguration : IEntityTypeConfiguration<M03PriceListLine>
{
    public void Configure(EntityTypeBuilder<M03PriceListLine> e)
    {
        e.ToTable("m03_price_list_line", table =>
        {
            table.HasCheckConstraint("ck_m03_price_line_rates", "\"Rate\" >= 0 AND (\"MinimumRate\" IS NULL OR \"MinimumRate\" >= 0)");
            table.HasCheckConstraint("ck_m03_price_line_margin", "\"MinimumMarginPercent\" IS NULL OR (\"MinimumMarginPercent\" >= 0 AND \"MinimumMarginPercent\" <= 100)");
        });
        e.HasKey(x => new { x.TenantId, x.PriceListLineId });
        e.Property(x => x.Rate).HasPrecision(18, 4);
        e.Property(x => x.MinimumRate).HasPrecision(18, 4);
        e.Property(x => x.MinimumMarginPercent).HasPrecision(7, 4);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasOne<M03PriceList>().WithMany().HasForeignKey(x => new { x.TenantId, x.PriceListId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.TenantId, x.PriceListId, x.ProductId }).IsUnique();
    }
}
