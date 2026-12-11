using Berynx.Domain.Accounting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Accounting;

public sealed class VoucherConfiguration : IEntityTypeConfiguration<M12Voucher>
{
    public void Configure(EntityTypeBuilder<M12Voucher> e)
    {
        e.ToTable("m12_voucher", table =>
        {
            table.HasCheckConstraint("CK_m12_voucher_amounts",
                "\"TotalDebit\" > 0 AND \"TotalDebit\" = \"TotalCredit\"");
        });
        e.HasKey(x => new { x.TenantId, x.VoucherId });
        e.Property(x => x.Number).HasMaxLength(32);
        e.Property(x => x.VoucherType).HasMaxLength(24);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.SourceModule).HasMaxLength(32);
        e.Property(x => x.IdempotencyKey).HasMaxLength(100);
        e.Property(x => x.Narration).HasMaxLength(1000);
        e.Property(x => x.TotalDebit).HasPrecision(18, 2);
        e.Property(x => x.TotalCredit).HasPrecision(18, 2);
        e.HasIndex(x => new { x.TenantId, x.BranchId, x.Number }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.VoucherDate, x.VoucherType });
        e.HasIndex(x => new { x.TenantId, x.ReversalOfVoucherId }).IsUnique()
            .HasFilter("\"ReversalOfVoucherId\" IS NOT NULL");
        e.HasOne<M12Voucher>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ReversalOfVoucherId }).OnDelete(DeleteBehavior.Restrict);
    }
}
