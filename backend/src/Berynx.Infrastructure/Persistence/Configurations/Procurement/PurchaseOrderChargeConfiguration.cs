using Berynx.Domain.Procurement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Procurement;

public sealed class PurchaseOrderChargeConfiguration : IEntityTypeConfiguration<M07PurchaseOrderCharge>
{
    public void Configure(EntityTypeBuilder<M07PurchaseOrderCharge> e)
    {
        e.ToTable("m07_purchase_order_charge", table =>
            table.HasCheckConstraint("CK_m07_purchase_order_charge_amounts",
                "\"Amount\" >= 0 AND \"GstPercent\" BETWEEN 0 AND 100 AND \"TaxAmount\" >= 0 AND \"Total\" >= 0"));
        e.HasKey(x => new { x.TenantId, x.ChargeId });
        e.Property(x => x.Description).HasMaxLength(240);
        e.Property(x => x.Amount).HasPrecision(18, 2);
        e.Property(x => x.GstPercent).HasPrecision(7, 4);
        e.Property(x => x.TaxAmount).HasPrecision(18, 2);
        e.Property(x => x.Total).HasPrecision(18, 2);
        e.HasOne<M07PurchaseOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseOrderId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
