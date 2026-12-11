using Berynx.Domain.Masters;
using Berynx.Domain.Quotations;
using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.SalesOrders;

public sealed class SalesOrderLineConfiguration : IEntityTypeConfiguration<M06SalesOrderLine>
{
    public void Configure(EntityTypeBuilder<M06SalesOrderLine> e)
    {
        e.ToTable("m06_sales_order_line", table =>
        {
            table.HasCheckConstraint("CK_m06_sales_order_line_values",
                "\"OrderedQuantity\" > 0 AND \"Rate\" >= 0 AND \"DiscountPercent\" BETWEEN 0 AND 100 AND \"GstPercent\" >= 0 AND \"DeliveredQuantity\" >= 0 AND \"InvoicedQuantity\" >= 0 AND \"PaidAmount\" >= 0");
        });
        e.HasKey(x => new { x.TenantId, x.LineId });
        e.Property(x => x.ProductNameSnapshot).HasMaxLength(200);
        e.Property(x => x.ProductCategorySnapshot).HasMaxLength(48);
        e.Property(x => x.UnitCode).HasMaxLength(16);
        e.Property(x => x.OrderedQuantity).HasPrecision(18, 3);
        e.Property(x => x.DeliveredQuantity).HasPrecision(18, 3);
        e.Property(x => x.InvoicedQuantity).HasPrecision(18, 3);
        e.Property(x => x.PaidAmount).HasPrecision(18, 2);
        e.Property(x => x.Rate).HasPrecision(18, 4);
        e.Property(x => x.DiscountPercent).HasPrecision(7, 4);
        e.Property(x => x.GstPercent).HasPrecision(7, 4);
        e.Property(x => x.TaxableAmount).HasPrecision(18, 2);
        e.Property(x => x.CgstAmount).HasPrecision(18, 2);
        e.Property(x => x.SgstAmount).HasPrecision(18, 2);
        e.Property(x => x.IgstAmount).HasPrecision(18, 2);
        e.Property(x => x.TaxAmount).HasPrecision(18, 2);
        e.Property(x => x.Total).HasPrecision(18, 2);
        e.Property(x => x.TaxSnapshotJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.SalesOrderId });
        e.HasIndex(x => new { x.TenantId, x.SourceQuotationLineId });
        e.HasOne<M06SalesOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.SalesOrderId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M05QuotationLine>().WithMany().HasForeignKey(x => new { x.TenantId, x.SourceQuotationLineId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
