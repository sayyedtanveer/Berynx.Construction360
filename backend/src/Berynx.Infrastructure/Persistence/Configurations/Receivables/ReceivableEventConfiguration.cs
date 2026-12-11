using Berynx.Domain.Receivables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Receivables;

public sealed class ReceivableEventConfiguration : IEntityTypeConfiguration<M11ReceivableEvent>
{
    public void Configure(EntityTypeBuilder<M11ReceivableEvent> e)
    {
        e.ToTable("m11_receivable_event");
        e.HasKey(x => new { x.TenantId, x.EventId });
        e.Property(x => x.EventType).HasMaxLength(40);
        e.Property(x => x.DetailJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.ReceiptId, x.OccurredAt });
        e.HasOne<M11Receipt>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ReceiptId }).OnDelete(DeleteBehavior.Restrict);
    }
}
