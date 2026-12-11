using Berynx.Domain.Expenses;
using Berynx.Domain.Masters;
using Berynx.Domain.Accounting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Expenses;

public sealed class ExpenseConfiguration : IEntityTypeConfiguration<M14Expense>
{
    public void Configure(EntityTypeBuilder<M14Expense> e)
    {
        e.ToTable("m14_expense", table =>
        {
            table.HasCheckConstraint("CK_m14_expense_amount", "\"Amount\" > 0");
            table.HasCheckConstraint("CK_m14_expense_gst", "\"GstAmount\" >= 0 AND \"GstAmount\" <= \"Amount\"");
        });
        e.HasKey(x => new { x.TenantId, x.ExpenseId });
        e.Property(x => x.Status).HasMaxLength(32);
        e.Property(x => x.Description).HasMaxLength(1000);
        e.Property(x => x.PaidFromLedgerCode).HasMaxLength(64);
        e.Property(x => x.SupplierGstin).HasMaxLength(15);
        e.Property(x => x.SupplierBillNumber).HasMaxLength(64);
        e.Property(x => x.AttachmentReference).HasMaxLength(500);
        e.Property(x => x.ApprovalComment).HasMaxLength(1000);
        e.Property(x => x.IdempotencyKey).HasMaxLength(100);
        e.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.VendorPartyId, x.SupplierBillNumber, x.Amount }).IsUnique()
            .HasFilter("\"SupplierBillNumber\" <> ''");
        e.HasOne<M14ExpenseCategory>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.CategoryId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Party>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.VendorPartyId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M12Voucher>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.VoucherId }).OnDelete(DeleteBehavior.Restrict);
    }
}
