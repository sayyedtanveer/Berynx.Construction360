using Berynx.Domain.Accounting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Accounting;

public sealed class LedgerMappingEventConfiguration : IEntityTypeConfiguration<M12LedgerMappingEvent>
{
    public void Configure(EntityTypeBuilder<M12LedgerMappingEvent> e)
    {
        e.ToTable("m12_ledger_mapping_event");
        e.HasKey(x => new { x.TenantId, x.EventId });
        e.Property(x => x.EventType).HasMaxLength(32);
        e.Property(x => x.DetailJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.MappingId, x.OccurredAt });
        e.HasOne<M12LedgerMapping>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.MappingId }).OnDelete(DeleteBehavior.Restrict);
    }
}
