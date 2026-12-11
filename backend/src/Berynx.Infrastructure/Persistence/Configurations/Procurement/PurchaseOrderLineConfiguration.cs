using Berynx.Domain.Masters;
using Berynx.Domain.Procurement;
using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Procurement;

public sealed class PurchaseOrderLineConfiguration : IEntityTypeConfiguration<M07PurchaseOrderLine>
{
    public void Configure(EntityTypeBuilder<M07PurchaseOrderLine> e)
    {
        e.ToTable("m07_purchase_order_line", table =>
            table.HasCheckConstraint("CK_m07_purchase_order_line_amounts",
                "\"OrderedQuantity\" > 0 AND \"ReceivedQuantity\" >= 0 AND \"Rate\" >= 0 AND \"GstPercent\" BETWEEN 0 AND 100 AND \"TaxableAmount\" >= 0 AND \"TaxAmount\" >= 0 AND \"Total\" >= 0"));
        e.HasKey(x => new { x.TenantId, x.PurchaseOrderLineId });
        e.Property(x => x.ProductCodeSnapshot).HasMaxLength(48);
        e.Property(x => x.ProductNameSnapshot).HasMaxLength(240);
        e.Property(x => x.ProductCategorySnapshot).HasMaxLength(40);
        e.Property(x => x.UnitCode).HasMaxLength(24);
        e.Property(x => x.OrderedQuantity).HasPrecision(18, 3);
        e.Property(x => x.ReceivedQuantity).HasPrecision(18, 3);
        e.Property(x => x.Rate).HasPrecision(18, 4);
        e.Property(x => x.GstPercent).HasPrecision(7, 4);
        e.Property(x => x.TaxableAmount).HasPrecision(18, 2);
        e.Property(x => x.TaxAmount).HasPrecision(18, 2);
        e.Property(x => x.Total).HasPrecision(18, 2);
        e.Property(x => x.TaxSnapshotJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.PurchaseOrderId });
        e.HasIndex(x => new { x.TenantId, x.SourceSalesOrderLineId });
        e.HasOne<M07PurchaseOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseOrderId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M06SalesOrderLine>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.SourceSalesOrderLineId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
