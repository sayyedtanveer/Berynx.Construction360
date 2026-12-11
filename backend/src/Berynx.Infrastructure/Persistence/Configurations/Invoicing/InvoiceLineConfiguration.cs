using Berynx.Domain.Invoicing;
using Berynx.Domain.Masters;
using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Invoicing;

public sealed class InvoiceLineConfiguration : IEntityTypeConfiguration<M10InvoiceLine>
{
    public void Configure(EntityTypeBuilder<M10InvoiceLine> e)
    {
        e.ToTable("m10_invoice_line", table =>
            table.HasCheckConstraint("CK_m10_invoice_line_amounts",
                "\"Quantity\" > 0 AND \"Rate\" >= 0 AND \"TaxableAmount\" >= 0 AND \"TaxPercent\" >= 0 AND \"TotalAmount\" >= 0"));
        e.HasKey(x => new { x.TenantId, x.InvoiceLineId });
        e.Property(x => x.ProductNameSnapshot).HasMaxLength(240);
        e.Property(x => x.HsnCodeSnapshot).HasMaxLength(16);
        e.Property(x => x.UnitCodeSnapshot).HasMaxLength(24);
        e.Property(x => x.ChallanReferencesJson).HasColumnType("jsonb");
        e.Property(x => x.Quantity).HasPrecision(18, 3);
        e.Property(x => x.Rate).HasPrecision(18, 4);
        e.Property(x => x.TaxableAmount).HasPrecision(18, 2);
        e.Property(x => x.TaxPercent).HasPrecision(7, 4);
        e.Property(x => x.CgstAmount).HasPrecision(18, 2);
        e.Property(x => x.SgstAmount).HasPrecision(18, 2);
        e.Property(x => x.IgstAmount).HasPrecision(18, 2);
        e.Property(x => x.TotalAmount).HasPrecision(18, 2);
        e.Property(x => x.TaxSnapshotJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.InvoiceId });
        e.HasOne<M10Invoice>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.InvoiceId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M06SalesOrder>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.SalesOrderId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M06SalesOrderLine>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.SalesOrderLineId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Product>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
    }
}
