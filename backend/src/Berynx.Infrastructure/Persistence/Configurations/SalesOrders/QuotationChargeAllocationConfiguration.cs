using Berynx.Domain.Quotations;
using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.SalesOrders;

public sealed class QuotationChargeAllocationConfiguration : IEntityTypeConfiguration<M06QuotationChargeAllocation>
{
    public void Configure(EntityTypeBuilder<M06QuotationChargeAllocation> e)
    {
        e.ToTable("m06_quotation_charge_allocation", table =>
            table.HasCheckConstraint("CK_m06_quotation_charge_allocation_values",
                "\"Amount\" >= 0 AND \"CgstAmount\" >= 0 AND \"SgstAmount\" >= 0 AND \"IgstAmount\" >= 0 AND \"TaxAmount\" >= 0"));
        e.HasKey(x => new { x.TenantId, x.AllocationId });
        e.Property(x => x.Amount).HasPrecision(18, 2);
        e.Property(x => x.CgstAmount).HasPrecision(18, 2);
        e.Property(x => x.SgstAmount).HasPrecision(18, 2);
        e.Property(x => x.IgstAmount).HasPrecision(18, 2);
        e.Property(x => x.TaxAmount).HasPrecision(18, 2);
        e.HasIndex(x => new { x.TenantId, x.QuotationChargeId });
        e.HasIndex(x => new { x.TenantId, x.SalesOrderChargeId }).IsUnique();
        e.HasOne<M05Quotation>().WithMany().HasForeignKey(x => new { x.TenantId, x.QuotationId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M05QuotationCharge>().WithMany().HasForeignKey(x => new { x.TenantId, x.QuotationChargeId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M06SalesOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.SalesOrderId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M06SalesOrderCharge>().WithMany().HasForeignKey(x => new { x.TenantId, x.SalesOrderChargeId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
