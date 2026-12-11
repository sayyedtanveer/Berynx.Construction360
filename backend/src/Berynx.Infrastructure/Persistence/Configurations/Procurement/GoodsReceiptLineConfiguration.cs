using Berynx.Domain.Procurement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Procurement;

public sealed class GoodsReceiptLineConfiguration : IEntityTypeConfiguration<M07GoodsReceiptLine>
{
    public void Configure(EntityTypeBuilder<M07GoodsReceiptLine> e)
    {
        e.ToTable("m07_goods_receipt_line", table =>
            table.HasCheckConstraint("CK_m07_goods_receipt_line_quantities",
                "\"ReceivedQuantity\" > 0 AND \"DamagedQuantity\" >= 0 AND \"DamagedQuantity\" <= \"ReceivedQuantity\" AND \"ShortQuantity\" >= 0"));
        e.HasKey(x => new { x.TenantId, x.GoodsReceiptLineId });
        e.Property(x => x.ReceivedQuantity).HasPrecision(18, 3);
        e.Property(x => x.DamagedQuantity).HasPrecision(18, 3);
        e.Property(x => x.ShortQuantity).HasPrecision(18, 3);
        e.Property(x => x.ExceptionReason).HasMaxLength(500);
        e.Property(x => x.LotOrHeatNumber).HasMaxLength(100);
        e.Property(x => x.ManufacturerName).HasMaxLength(160);
        e.Property(x => x.MtcReference).HasMaxLength(500);
        e.HasIndex(x => new { x.TenantId, x.GoodsReceiptId });
        e.HasIndex(x => new { x.TenantId, x.PurchaseOrderLineId });
        e.HasOne<M07GoodsReceipt>().WithMany().HasForeignKey(x => new { x.TenantId, x.GoodsReceiptId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M07PurchaseOrderLine>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.PurchaseOrderLineId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
