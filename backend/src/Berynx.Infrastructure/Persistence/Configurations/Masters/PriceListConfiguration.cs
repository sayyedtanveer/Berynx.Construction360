using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class PriceListConfiguration : IEntityTypeConfiguration<M03PriceList>
{
    public void Configure(EntityTypeBuilder<M03PriceList> e)
    {
        e.ToTable("m03_price_list", table =>
        {
            table.HasCheckConstraint("ck_m03_price_list_dates", "\"ValidTo\" IS NULL OR \"ValidTo\" >= \"ValidFrom\"");
            table.HasCheckConstraint("ck_m03_price_list_scope",
                "(CASE WHEN \"CustomerPartyId\" IS NOT NULL THEN 1 ELSE 0 END + CASE WHEN \"CustomerGroup\" IS NOT NULL THEN 1 ELSE 0 END + CASE WHEN \"IsDefault\" THEN 1 ELSE 0 END) = 1");
            table.HasCheckConstraint("ck_m03_price_list_basis",
                "\"PriceBasis\" IN ('ExPlant','Delivered','Site')");
        });
        e.HasKey(x => new { x.TenantId, x.PriceListId });
        e.Property(x => x.Name).HasMaxLength(160);
        e.Property(x => x.CustomerGroup).HasMaxLength(100);
        e.Property(x => x.PriceBasis).HasMaxLength(16).HasDefaultValue("ExPlant");
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.CustomerPartyId, x.PriceBasis, x.ValidFrom }).IsUnique()
            .HasFilter("\"CustomerPartyId\" IS NOT NULL");
        e.HasIndex(x => new { x.TenantId, x.CustomerGroup, x.PriceBasis, x.ValidFrom }).IsUnique()
            .HasFilter("\"CustomerGroup\" IS NOT NULL");
        e.HasIndex(x => new { x.TenantId, x.PriceBasis, x.ValidFrom }).IsUnique().HasFilter("\"IsDefault\"");
    }
}
