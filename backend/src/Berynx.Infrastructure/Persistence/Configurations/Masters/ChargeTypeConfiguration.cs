using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class ChargeTypeConfiguration : IEntityTypeConfiguration<M03ChargeType>
{
    public void Configure(EntityTypeBuilder<M03ChargeType> e)
    {
        e.ToTable("m03_charge_type");
        e.HasKey(x => new { x.TenantId, x.ChargeTypeId });
        e.Property(x => x.Code).HasMaxLength(48);
        e.Property(x => x.Name).HasMaxLength(100);
        e.Property(x => x.LedgerCode).HasMaxLength(64);
        e.Property(x => x.HsnCode).HasMaxLength(16);
        e.Property(x => x.DefaultSurchargeRate).HasPrecision(18, 4);
        e.Property(x => x.DefaultTaxRatePercent).HasPrecision(7, 4);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
    }
}
