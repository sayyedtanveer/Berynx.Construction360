using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class TaxRateConfiguration : IEntityTypeConfiguration<M03TaxRate>
{
    public void Configure(EntityTypeBuilder<M03TaxRate> e)
    {
        e.ToTable("m03_tax_rate", table =>
        {
            table.HasCheckConstraint("ck_m03_tax_rate_range", "\"RatePercent\" >= 0 AND \"RatePercent\" <= 100");
            table.HasCheckConstraint("ck_m03_tax_rate_dates", "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" >= \"EffectiveFrom\"");
        });
        e.HasKey(x => new { x.TenantId, x.TaxRateId });
        e.Property(x => x.Version).IsConcurrencyToken();
        e.Property(x => x.HsnCode).HasMaxLength(16);
        e.Property(x => x.RatePercent).HasPrecision(7, 4);
        e.Property(x => x.Reason).HasMaxLength(500);
        e.HasIndex(x => new { x.TenantId, x.HsnCode, x.EffectiveFrom }).IsUnique();
    }
}
