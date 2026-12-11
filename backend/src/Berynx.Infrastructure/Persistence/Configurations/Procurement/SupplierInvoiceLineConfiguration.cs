using Berynx.Domain.Masters;
using Berynx.Domain.Procurement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Procurement;

public sealed class SupplierInvoiceLineConfiguration : IEntityTypeConfiguration<M07SupplierInvoiceLine>
{
    public void Configure(EntityTypeBuilder<M07SupplierInvoiceLine> e)
    {
        e.ToTable("m07_supplier_invoice_line", table =>
            table.HasCheckConstraint("CK_m07_supplier_invoice_line_amounts",
                "\"Quantity\" > 0 AND \"Rate\" >= 0 AND \"GstPercent\" BETWEEN 0 AND 100 AND \"TaxableAmount\" >= 0 AND \"TaxAmount\" >= 0"));
        e.HasKey(x => new { x.TenantId, x.InvoiceLineId });
        e.Property(x => x.Description).HasMaxLength(240);
        e.Property(x => x.HsnCode).HasMaxLength(8);
        e.Property(x => x.UnitCode).HasMaxLength(24);
        e.Property(x => x.Quantity).HasPrecision(18, 3);
        e.Property(x => x.Rate).HasPrecision(18, 4);
        e.Property(x => x.GstPercent).HasPrecision(7, 4);
        e.Property(x => x.TaxableAmount).HasPrecision(18, 2);
        e.Property(x => x.TaxAmount).HasPrecision(18, 2);
        e.Property(x => x.TaxSnapshotJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.SupplierInvoiceId });
        e.HasOne<M07SupplierInvoice>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierInvoiceId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M07PurchaseOrderLine>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.PurchaseOrderLineId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M07GoodsReceiptLine>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.GoodsReceiptLineId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
