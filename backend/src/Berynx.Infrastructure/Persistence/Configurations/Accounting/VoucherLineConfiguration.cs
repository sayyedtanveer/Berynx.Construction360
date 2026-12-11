using Berynx.Domain.Accounting;
using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Accounting;

public sealed class VoucherLineConfiguration : IEntityTypeConfiguration<M12VoucherLine>
{
    public void Configure(EntityTypeBuilder<M12VoucherLine> e)
    {
        e.ToTable("m12_voucher_line", table =>
        {
            table.HasCheckConstraint("CK_m12_voucher_line_side",
                "(\"Debit\" > 0 AND \"Credit\" = 0) OR (\"Credit\" > 0 AND \"Debit\" = 0)");
        });
        e.HasKey(x => new { x.TenantId, x.VoucherLineId });
        e.Property(x => x.LedgerCode).HasMaxLength(64);
        e.Property(x => x.Narration).HasMaxLength(500);
        e.Property(x => x.Debit).HasPrecision(18, 2);
        e.Property(x => x.Credit).HasPrecision(18, 2);
        e.HasIndex(x => new { x.TenantId, x.VoucherId });
        e.HasIndex(x => new { x.TenantId, x.LedgerCode, x.BranchId });
        e.HasIndex(x => new { x.TenantId, x.SalesOrderId, x.TripId });
        e.HasOne<M12Voucher>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.VoucherId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Party>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.PartyId }).OnDelete(DeleteBehavior.Restrict);
    }
}
