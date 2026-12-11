using Berynx.Domain.Accounting;
using Berynx.Domain.Masters;
using Berynx.Domain.Receivables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Receivables;

public sealed class ReceiptConfiguration : IEntityTypeConfiguration<M11Receipt>
{
    public void Configure(EntityTypeBuilder<M11Receipt> e)
    {
        e.ToTable("m11_receipt", table =>
            table.HasCheckConstraint("CK_m11_receipt_amounts",
                "\"Amount\" > 0 AND \"TdsAmount\" >= 0 AND \"BankCharges\" >= 0 AND \"AllocatedAmount\" >= 0 AND \"AdvanceAmount\" >= 0"));
        e.HasKey(x => new { x.TenantId, x.ReceiptId });
        e.Property(x => x.Number).HasMaxLength(16);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.PaymentMethod).HasMaxLength(24);
        e.Property(x => x.ReferenceNumber).HasMaxLength(100);
        e.Property(x => x.Amount).HasPrecision(18, 2);
        e.Property(x => x.TdsAmount).HasPrecision(18, 2);
        e.Property(x => x.BankCharges).HasPrecision(18, 2);
        e.Property(x => x.AllocatedAmount).HasPrecision(18, 2);
        e.Property(x => x.AdvanceAmount).HasPrecision(18, 2);
        e.Property(x => x.AdvanceRefundedAmount).HasPrecision(18, 2);
        e.Property(x => x.ChequeStatus).HasMaxLength(24);
        e.Property(x => x.CancellationReason).HasMaxLength(1000);
        e.Property(x => x.Notes).HasMaxLength(2000);
        e.Property(x => x.IdempotencyKey).HasMaxLength(100);
        e.Property(x => x.Version).IsConcurrencyToken();
        // bank reconciliation columns (BR-M11-11)
        e.Property(x => x.BankReference).HasMaxLength(100);
        // write-off columns (BR-M11-08)
        e.Property(x => x.WrittenOffAmount).HasPrecision(18, 2);
        e.Property(x => x.WriteOffReason).HasMaxLength(1000);
        e.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.CustomerPartyId, x.ReceiptDate, x.Status });
        e.HasOne<Berynx.Domain.IdentityAccess.M02ApprovalRequest>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.WriteOffApprovalId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Berynx.Domain.Invoicing.M10Invoice>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.WriteOffInvoiceId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M12Voucher>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.WriteOffVoucherId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Party>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.CustomerPartyId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M12Voucher>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.VoucherId }).OnDelete(DeleteBehavior.Restrict);
    }
}
