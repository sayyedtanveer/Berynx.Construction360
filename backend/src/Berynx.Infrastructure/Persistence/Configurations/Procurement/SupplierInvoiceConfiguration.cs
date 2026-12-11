using Berynx.Domain.Masters;
using Berynx.Domain.Procurement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Procurement;

public sealed class SupplierInvoiceConfiguration : IEntityTypeConfiguration<M07SupplierInvoice>
{
    public void Configure(EntityTypeBuilder<M07SupplierInvoice> e)
    {
        e.ToTable("m07_supplier_invoice", table =>
        {
            table.HasCheckConstraint("CK_m07_supplier_invoice_amounts",
                "\"Subtotal\" >= 0 AND \"TaxTotal\" >= 0 AND \"Total\" >= 0 AND \"PaidAmount\" >= 0 AND \"PaidAmount\" <= \"Total\" AND \"TdsWithheld\" >= 0");
            table.HasCheckConstraint("CK_m07_supplier_invoice_status",
                "\"Status\" IN ('Draft', 'Matched', 'Pending approval', 'Posted', 'Part-paid', 'Paid', 'Cancelled')");
        });
        e.HasKey(x => new { x.TenantId, x.SupplierInvoiceId });
        e.Property(x => x.Number).HasMaxLength(48);
        e.Property(x => x.SupplierInvoiceNumber).HasMaxLength(80);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.Subtotal).HasPrecision(18, 2);
        e.Property(x => x.TaxTotal).HasPrecision(18, 2);
        e.Property(x => x.Total).HasPrecision(18, 2);
        e.Property(x => x.PaidAmount).HasPrecision(18, 2);
        e.Property(x => x.TdsWithheld).HasPrecision(18, 2);
        e.Property(x => x.AttachmentReference).HasMaxLength(500);
        e.Property(x => x.Notes).HasMaxLength(2000);
        e.Property(x => x.SubmissionFingerprint).HasMaxLength(64);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.SupplierPartyId, x.SupplierInvoiceNumber, x.InvoiceDate }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.SupplierPartyId, x.DueDate, x.Status });
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierPartyId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M07PurchaseOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseOrderId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
