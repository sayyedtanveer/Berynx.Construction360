using Berynx.Domain.DeliveryChallans;
using Berynx.Domain.Invoicing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Invoicing;

public sealed class InvoiceChallanConfiguration : IEntityTypeConfiguration<M10InvoiceChallan>
{
    public void Configure(EntityTypeBuilder<M10InvoiceChallan> e)
    {
        e.ToTable("m10_invoice_challan", table =>
            table.HasCheckConstraint("CK_m10_invoice_challan_values",
                "\"Quantity\" > 0 AND \"DeliveredValueSnapshot\" >= 0"));
        e.HasKey(x => new { x.TenantId, x.InvoiceChallanId });
        e.Property(x => x.Quantity).HasPrecision(18, 3);
        e.Property(x => x.DeliveredValueSnapshot).HasPrecision(18, 2);
        e.HasIndex(x => new { x.TenantId, x.ChallanId }).IsUnique()
            .HasFilter("\"ReleasedAt\" IS NULL");
        e.HasOne<M10Invoice>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.InvoiceId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M09DeliveryChallan>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ChallanId }).OnDelete(DeleteBehavior.Restrict);
    }
}
