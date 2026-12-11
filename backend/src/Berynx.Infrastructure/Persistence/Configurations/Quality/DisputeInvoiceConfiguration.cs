using Berynx.Domain.Invoicing;
using Berynx.Domain.Quality;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Quality;

public sealed class DisputeInvoiceConfiguration : IEntityTypeConfiguration<M19DisputeInvoice>
{
    public void Configure(EntityTypeBuilder<M19DisputeInvoice> e)
    {
        e.ToTable("m19_dispute_invoice");
        e.HasKey(x => new { x.TenantId, x.DisputeId, x.InvoiceId });
        e.HasOne<M19Dispute>().WithMany().HasForeignKey(x => new { x.TenantId, x.DisputeId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M10Invoice>().WithMany().HasForeignKey(x => new { x.TenantId, x.InvoiceId }).OnDelete(DeleteBehavior.Restrict);
    }
}
