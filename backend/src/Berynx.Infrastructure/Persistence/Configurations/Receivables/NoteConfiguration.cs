using Berynx.Domain.Accounting;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Masters;
using Berynx.Domain.Receivables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Receivables;

public sealed class NoteConfiguration : IEntityTypeConfiguration<M11Note>
{
    public void Configure(EntityTypeBuilder<M11Note> e)
    {
        e.ToTable("m11_note", table =>
            table.HasCheckConstraint("CK_m11_note_amounts",
                "\"TaxableAmount\" > 0 AND \"TaxPercent\" >= 0 AND \"TotalAmount\" > 0"));
        e.HasKey(x => new { x.TenantId, x.NoteId });
        e.Property(x => x.NoteType).HasMaxLength(16);
        e.Property(x => x.Number).HasMaxLength(16);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.ReasonCategory).HasMaxLength(32);
        e.Property(x => x.Reason).HasMaxLength(1000);
        e.Property(x => x.TaxTreatment).HasMaxLength(24);
        e.Property(x => x.TaxableAmount).HasPrecision(18, 2);
        e.Property(x => x.TaxPercent).HasPrecision(7, 4);
        e.Property(x => x.CgstAmount).HasPrecision(18, 2);
        e.Property(x => x.SgstAmount).HasPrecision(18, 2);
        e.Property(x => x.IgstAmount).HasPrecision(18, 2);
        e.Property(x => x.RoundOffAmount).HasPrecision(18, 2);
        e.Property(x => x.TotalAmount).HasPrecision(18, 2);
        e.Property(x => x.IdempotencyKey).HasMaxLength(100);
        e.Property(x => x.CancellationReason).HasMaxLength(1000);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.CustomerPartyId, x.NoteDate, x.Status });
        e.HasIndex(x => new { x.TenantId, x.InvoiceId });
        e.HasOne<M03Party>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.CustomerPartyId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M10Invoice>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.InvoiceId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M12Voucher>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.VoucherId }).OnDelete(DeleteBehavior.Restrict);
    }
}
