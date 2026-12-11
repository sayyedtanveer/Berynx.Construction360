using Berynx.Domain.Quotations;
using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.SalesOrders;

public sealed class SalesOrderChargeConfiguration : IEntityTypeConfiguration<M06SalesOrderCharge>
{
    public void Configure(EntityTypeBuilder<M06SalesOrderCharge> e)
    {
        e.ToTable("m06_sales_order_charge", table =>
            table.HasCheckConstraint("CK_m06_sales_order_charge_values",
                "\"Amount\" >= 0 AND \"TaxRatePercent\" >= 0 AND \"TaxAmount\" >= 0 AND \"Total\" >= 0"));
        e.HasKey(x => new { x.TenantId, x.ChargeId });
        e.Property(x => x.Description).HasMaxLength(200);
        e.Property(x => x.Amount).HasPrecision(18, 2);
        e.Property(x => x.TaxRatePercent).HasPrecision(7, 4);
        e.Property(x => x.CgstAmount).HasPrecision(18, 2);
        e.Property(x => x.SgstAmount).HasPrecision(18, 2);
        e.Property(x => x.IgstAmount).HasPrecision(18, 2);
        e.Property(x => x.TaxAmount).HasPrecision(18, 2);
        e.Property(x => x.Total).HasPrecision(18, 2);
        e.Property(x => x.TaxSnapshotJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.SalesOrderId });
        e.HasOne<M06SalesOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.SalesOrderId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M05QuotationCharge>().WithMany().HasForeignKey(x => new { x.TenantId, x.SourceQuotationChargeId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
