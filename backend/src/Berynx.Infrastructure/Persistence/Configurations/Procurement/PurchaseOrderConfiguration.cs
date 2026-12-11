using Berynx.Domain.Masters;
using Berynx.Domain.Procurement;
using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Procurement;

public sealed class PurchaseOrderConfiguration : IEntityTypeConfiguration<M07PurchaseOrder>
{
    public void Configure(EntityTypeBuilder<M07PurchaseOrder> e)
    {
        e.ToTable("m07_purchase_order", table =>
            table.HasCheckConstraint("CK_m07_purchase_order_amounts",
                "\"Subtotal\" >= 0 AND \"ChargesTotal\" >= 0 AND \"TaxTotal\" >= 0 AND \"Total\" >= 0"));
        e.HasKey(x => new { x.TenantId, x.PurchaseOrderId });
        e.Property(x => x.Number).HasMaxLength(48);
        e.Property(x => x.SupplierNameSnapshot).HasMaxLength(240);
        e.Property(x => x.SupplierGstinSnapshot).HasMaxLength(15);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.PaymentTermsSnapshot).HasMaxLength(1000);
        e.Property(x => x.DeliveryTermsSnapshot).HasMaxLength(1000);
        e.Property(x => x.Notes).HasMaxLength(4000);
        e.Property(x => x.ApprovalSnapshotJson).HasColumnType("jsonb");
        e.Property(x => x.IdempotencyKey).HasMaxLength(100);
        e.Property(x => x.CreatedByUserId).IsRequired();
        e.Property(x => x.Subtotal).HasPrecision(18, 2);
        e.Property(x => x.ChargesTotal).HasPrecision(18, 2);
        e.Property(x => x.TaxTotal).HasPrecision(18, 2);
        e.Property(x => x.Total).HasPrecision(18, 2);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.SupplierPartyId, x.OrderDate, x.Status });
        e.HasIndex(x => new { x.TenantId, x.SourceSalesOrderId });
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierPartyId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M06SalesOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.SourceSalesOrderId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
