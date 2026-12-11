using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class RmcRateCardConfiguration : IEntityTypeConfiguration<M03RmcRateCard>
{
    public void Configure(EntityTypeBuilder<M03RmcRateCard> e)
    {
        e.ToTable("m03_rmc_rate_card", table =>
        {
            table.HasCheckConstraint("ck_m03_rmc_rate_card_rate", "\"Rate\" >= 0");
            table.HasCheckConstraint("ck_m03_rmc_rate_card_dates", "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" >= \"EffectiveFrom\"");
            table.HasCheckConstraint("ck_m03_rmc_rate_card_basis",
                "\"PriceBasis\" IN ('ExPlant','Delivered','Site')");
        });
        e.HasKey(x => new { x.TenantId, x.RateCardId });
        e.Property(x => x.Grade).HasMaxLength(32);
        e.Property(x => x.SlumpBand).HasMaxLength(32);
        e.Property(x => x.AdmixtureCode).HasMaxLength(64);
        e.Property(x => x.PumpType).HasMaxLength(32);
        e.Property(x => x.PriceBasis).HasMaxLength(16).HasDefaultValue("ExPlant");
        e.Property(x => x.Rate).HasPrecision(18, 4);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasOne<M03Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new
        {
            x.TenantId, x.ProductId, x.Grade, x.SlumpBand, x.AdmixtureCode, x.PumpType, x.PriceBasis, x.EffectiveFrom
        }).IsUnique();
    }
}
