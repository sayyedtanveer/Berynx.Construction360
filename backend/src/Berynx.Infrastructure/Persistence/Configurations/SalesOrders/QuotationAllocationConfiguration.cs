using Berynx.Domain.Quotations;
using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.SalesOrders;

public sealed class QuotationAllocationConfiguration : IEntityTypeConfiguration<M06QuotationAllocation>
{
    public void Configure(EntityTypeBuilder<M06QuotationAllocation> e)
    {
        e.ToTable("m06_quotation_allocation", table =>
            table.HasCheckConstraint("CK_m06_quotation_allocation_quantity", "\"Quantity\" > 0"));
        e.HasKey(x => new { x.TenantId, x.AllocationId });
        e.Property(x => x.Quantity).HasPrecision(18, 3);
        e.HasIndex(x => new { x.TenantId, x.QuotationLineId });
        e.HasIndex(x => new { x.TenantId, x.SalesOrderLineId }).IsUnique();
        e.HasOne<M05Quotation>().WithMany().HasForeignKey(x => new { x.TenantId, x.QuotationId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M05QuotationLine>().WithMany().HasForeignKey(x => new { x.TenantId, x.QuotationLineId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M06SalesOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.SalesOrderId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M06SalesOrderLine>().WithMany().HasForeignKey(x => new { x.TenantId, x.SalesOrderLineId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
