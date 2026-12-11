using Berynx.Domain.Invoicing;
using Berynx.Domain.Receivables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Receivables;

public sealed class ReceiptAllocationConfiguration : IEntityTypeConfiguration<M11ReceiptAllocation>
{
    public void Configure(EntityTypeBuilder<M11ReceiptAllocation> e)
    {
        e.ToTable("m11_receipt_allocation", table =>
            table.HasCheckConstraint("CK_m11_receipt_allocation_amount", "\"Amount\" > 0"));
        e.HasKey(x => new { x.TenantId, x.AllocationId });
        e.Property(x => x.Amount).HasPrecision(18, 2);
        e.HasIndex(x => new { x.TenantId, x.ReceiptId });
        e.HasIndex(x => new { x.TenantId, x.InvoiceId });
        e.HasOne<M11Receipt>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ReceiptId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M10Invoice>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.InvoiceId }).OnDelete(DeleteBehavior.Restrict);
    }
}
