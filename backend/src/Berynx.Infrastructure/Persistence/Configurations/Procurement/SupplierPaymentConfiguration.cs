using Berynx.Domain.Masters;
using Berynx.Domain.Procurement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Procurement;

public sealed class SupplierPaymentConfiguration : IEntityTypeConfiguration<M07SupplierPayment>
{
    public void Configure(EntityTypeBuilder<M07SupplierPayment> e)
    {
        e.ToTable("m07_supplier_payment", table =>
            table.HasCheckConstraint("CK_m07_supplier_payment_amounts",
                "\"GrossAmount\" > 0 AND \"TdsAmount\" >= 0 AND \"BankCharges\" >= 0 AND \"NetBankAmount\" >= 0 AND \"TdsAmount\" + \"BankCharges\" <= \"GrossAmount\""));
        e.HasKey(x => new { x.TenantId, x.SupplierPaymentId });
        e.Property(x => x.Number).HasMaxLength(48);
        e.Property(x => x.PaymentMode).HasMaxLength(32);
        e.Property(x => x.ReferenceNumber).HasMaxLength(100);
        e.Property(x => x.ReferenceKey).HasMaxLength(100);
        e.Property(x => x.SubmissionFingerprint).HasMaxLength(64);
        e.Property(x => x.WithholdingSnapshotJson).HasColumnType("jsonb");
        e.Property(x => x.GrossAmount).HasPrecision(18, 2);
        e.Property(x => x.TdsAmount).HasPrecision(18, 2);
        e.Property(x => x.BankCharges).HasPrecision(18, 2);
        e.Property(x => x.NetBankAmount).HasPrecision(18, 2);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique().HasFilter("\"BranchId\" IS NULL");
        e.HasIndex(x => new { x.TenantId, x.BranchId, x.Number }).IsUnique().HasFilter("\"BranchId\" IS NOT NULL");
        e.HasIndex(x => new { x.TenantId, x.SupplierPartyId, x.PaymentDate });
        e.HasIndex(x => new { x.TenantId, x.BranchId, x.PaymentMode, x.ReferenceKey }).IsUnique()
            .HasFilter("\"ReferenceKey\" IS NOT NULL AND \"Status\" = 'Posted'");
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierPartyId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
