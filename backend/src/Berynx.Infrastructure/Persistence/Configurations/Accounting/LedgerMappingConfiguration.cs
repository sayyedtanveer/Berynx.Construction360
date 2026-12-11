using Berynx.Domain.Accounting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Accounting;

public sealed class LedgerMappingConfiguration : IEntityTypeConfiguration<M12LedgerMapping>
{
    public void Configure(EntityTypeBuilder<M12LedgerMapping> e)
    {
        e.ToTable("m12_ledger_mapping", table =>
        {
            table.HasCheckConstraint("CK_m12_ledger_mapping_dates",
                "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" >= \"EffectiveFrom\"");
        });
        e.HasKey(x => new { x.TenantId, x.MappingId });
        e.Property(x => x.MappingCode).HasMaxLength(32);
        e.Property(x => x.Gstin).HasMaxLength(15);
        e.Property(x => x.LedgerCode).HasMaxLength(64);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.BranchId, x.Gstin, x.MappingCode, x.EffectiveFrom }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.BranchId, x.Gstin, x.MappingCode, x.IsActive, x.EffectiveFrom, x.EffectiveTo });
    }
}
