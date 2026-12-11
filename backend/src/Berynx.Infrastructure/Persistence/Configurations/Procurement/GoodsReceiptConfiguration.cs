using Berynx.Domain.Masters;
using Berynx.Domain.Delivery;
using Berynx.Domain.Procurement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Procurement;

public sealed class GoodsReceiptConfiguration : IEntityTypeConfiguration<M07GoodsReceipt>
{
    public void Configure(EntityTypeBuilder<M07GoodsReceipt> e)
    {
        e.ToTable("m07_goods_receipt", table =>
        {
            table.HasCheckConstraint("CK_m07_goods_receipt_status",
                "\"Status\" IN ('Draft', 'Pending approval', 'Posted', 'Cancelled')");
            table.HasCheckConstraint("CK_m07_goods_receipt_weights",
                "(\"GrossWeight\" IS NULL OR \"GrossWeight\" >= 0) AND (\"TareWeight\" IS NULL OR \"TareWeight\" >= 0) AND (\"NetWeight\" IS NULL OR \"NetWeight\" >= 0)");
            table.HasCheckConstraint("CK_m07_goods_receipt_direct_site",
                "(\"DirectSiteTripId\" IS NULL AND \"SupplierDeliveryReference\" IS NULL AND \"SupplierDeliveryReferenceKey\" IS NULL) OR " +
                "(\"DirectSiteTripId\" IS NOT NULL AND \"SiteId\" IS NOT NULL AND NULLIF(btrim(\"SupplierDeliveryReference\"), '') IS NOT NULL AND NULLIF(btrim(\"SupplierDeliveryReferenceKey\"), '') IS NOT NULL)");
        });
        e.HasKey(x => new { x.TenantId, x.GoodsReceiptId });
        e.Property(x => x.Number).HasMaxLength(48);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.VehicleNumber).HasMaxLength(32);
        e.Property(x => x.DriverName).HasMaxLength(120);
        e.Property(x => x.WeighbridgeSlipNumber).HasMaxLength(80);
        e.Property(x => x.GrossWeight).HasPrecision(18, 3);
        e.Property(x => x.TareWeight).HasPrecision(18, 3);
        e.Property(x => x.NetWeight).HasPrecision(18, 3);
        e.Property(x => x.AttachmentReference).HasMaxLength(500);
        e.Property(x => x.Remarks).HasMaxLength(2000);
        e.Property(x => x.SupplierDeliveryReference).HasMaxLength(100);
        e.Property(x => x.SupplierDeliveryReferenceKey).HasMaxLength(100);
        e.Property(x => x.IdempotencyKey).HasMaxLength(100);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.PurchaseOrderId, x.Status });
        e.HasIndex(x => new { x.TenantId, x.SupplierPartyId });
        e.HasIndex(x => new { x.TenantId, x.DirectSiteTripId }).IsUnique()
            .HasFilter("\"DirectSiteTripId\" IS NOT NULL AND \"Status\" <> 'Cancelled'");
        e.HasIndex(x => new { x.TenantId, x.SupplierPartyId, x.SupplierDeliveryReferenceKey }).IsUnique()
            .HasFilter("\"SupplierDeliveryReferenceKey\" IS NOT NULL AND \"Status\" <> 'Cancelled'");
        e.HasOne<M08Trip>().WithMany().HasForeignKey(x => new { x.TenantId, x.DirectSiteTripId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M07PurchaseOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseOrderId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierPartyId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
