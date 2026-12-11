using Berynx.Domain.Invoicing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Invoicing;

public sealed class InvoiceEventConfiguration : IEntityTypeConfiguration<M10InvoiceEvent>
{
    public void Configure(EntityTypeBuilder<M10InvoiceEvent> e)
    {
        e.ToTable("m10_invoice_event");
        e.HasKey(x => new { x.TenantId, x.EventId });
        e.Property(x => x.EventType).HasMaxLength(40);
        e.Property(x => x.DetailJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.InvoiceId, x.OccurredAt });
        e.HasOne<M10Invoice>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.InvoiceId }).OnDelete(DeleteBehavior.Restrict);
    }
}
