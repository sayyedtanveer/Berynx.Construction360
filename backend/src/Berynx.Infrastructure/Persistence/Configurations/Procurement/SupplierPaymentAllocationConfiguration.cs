using Berynx.Domain.Procurement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Procurement;

public sealed class SupplierPaymentAllocationConfiguration : IEntityTypeConfiguration<M07SupplierPaymentAllocation>
{
    public void Configure(EntityTypeBuilder<M07SupplierPaymentAllocation> e)
    {
        e.ToTable("m07_supplier_payment_allocation", table =>
            table.HasCheckConstraint("CK_m07_supplier_payment_allocation_amount", "\"Amount\" > 0"));
        e.HasKey(x => new { x.TenantId, x.AllocationId });
        e.Property(x => x.Amount).HasPrecision(18, 2);
        e.HasIndex(x => new { x.TenantId, x.SupplierPaymentId, x.SupplierInvoiceId });
        e.HasOne<M07SupplierPayment>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierPaymentId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M07SupplierInvoice>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierInvoiceId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
