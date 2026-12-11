using Berynx.Domain.Invoicing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Invoicing;

public sealed class InvoiceChargeConfiguration : IEntityTypeConfiguration<M10InvoiceCharge>
{
    public void Configure(EntityTypeBuilder<M10InvoiceCharge> e)
    {
        e.ToTable("m10_invoice_charge", table =>
            table.HasCheckConstraint("CK_m10_invoice_charge_amounts",
                "\"TaxableAmount\" >= 0 AND \"TaxPercent\" >= 0 AND \"TotalAmount\" >= 0"));
        e.HasKey(x => new { x.TenantId, x.InvoiceChargeId });
        e.Property(x => x.ChargeCode).HasMaxLength(32);
        e.Property(x => x.Description).HasMaxLength(240);
        e.Property(x => x.SacCode).HasMaxLength(16);
        e.Property(x => x.TaxableAmount).HasPrecision(18, 2);
        e.Property(x => x.TaxPercent).HasPrecision(7, 4);
        e.Property(x => x.CgstAmount).HasPrecision(18, 2);
        e.Property(x => x.SgstAmount).HasPrecision(18, 2);
        e.Property(x => x.IgstAmount).HasPrecision(18, 2);
        e.Property(x => x.TotalAmount).HasPrecision(18, 2);
        e.Property(x => x.WaiverReason).HasMaxLength(1000);
        e.Property(x => x.OverrideReason).HasMaxLength(1000);
        e.Property(x => x.TaxSnapshotJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.InvoiceId });
        e.HasOne<M10Invoice>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.InvoiceId }).OnDelete(DeleteBehavior.Restrict);
    }
}
