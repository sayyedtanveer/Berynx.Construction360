using Berynx.Domain.Accounting;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Invoicing;

public sealed class InvoiceConfiguration : IEntityTypeConfiguration<M10Invoice>
{
    public void Configure(EntityTypeBuilder<M10Invoice> e)
    {
        e.ToTable("m10_invoice", table =>
        {
            table.HasCheckConstraint("CK_m10_invoice_amounts",
                "\"TaxableAmount\" >= 0 AND \"CgstAmount\" >= 0 AND \"SgstAmount\" >= 0 AND \"IgstAmount\" >= 0 AND \"TcsAmount\" >= 0 AND \"TotalAmount\" >= 0");
        });
        e.HasKey(x => new { x.TenantId, x.InvoiceId });
        e.Property(x => x.Number).HasMaxLength(16);
        e.Property(x => x.IdempotencyKey).HasMaxLength(100);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.InvoiceType).HasMaxLength(32);
        e.Property(x => x.TaxTreatment).HasMaxLength(24);
        e.Property(x => x.BillingModeSnapshot).HasMaxLength(24);
        e.Property(x => x.PlaceOfSupplyStateCode).HasMaxLength(8);
        e.Property(x => x.CustomerNameSnapshot).HasMaxLength(240);
        e.Property(x => x.CustomerGstinSnapshot).HasMaxLength(15);
        e.Property(x => x.BranchGstinSnapshot).HasMaxLength(15);
        e.Property(x => x.TaxableAmount).HasPrecision(18, 2);
        e.Property(x => x.ChargesTaxableAmount).HasPrecision(18, 2);
        e.Property(x => x.CgstAmount).HasPrecision(18, 2);
        e.Property(x => x.SgstAmount).HasPrecision(18, 2);
        e.Property(x => x.IgstAmount).HasPrecision(18, 2);
        e.Property(x => x.TcsAmount).HasPrecision(18, 2);
        e.Property(x => x.TcsPriorFySalesSnapshot).HasPrecision(18, 2);
        e.Property(x => x.TcsOverrideReason).HasMaxLength(1000);
        e.Property(x => x.RoundOffAmount).HasPrecision(18, 2);
        e.Property(x => x.TotalAmount).HasPrecision(18, 2);
        e.Property(x => x.PlaceOfSupplyOverrideReason).HasMaxLength(1000);
        e.Property(x => x.Notes).HasMaxLength(2000);
        e.Property(x => x.PostingSnapshotJson).HasColumnType("jsonb");
        e.Property(x => x.EInvoiceStatus).HasMaxLength(24);
        e.Property(x => x.Irn).HasMaxLength(100);
        e.Property(x => x.AckNumber).HasMaxLength(100);
        e.Property(x => x.IrnCancelReason).HasMaxLength(1000);
        e.Property(x => x.EwayBillNumber).HasMaxLength(32);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.BranchId, x.Status, x.InvoiceDate });
        e.HasIndex(x => new { x.TenantId, x.CustomerPartyId, x.DueDate });
        e.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        e.HasOne<M03Party>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.CustomerPartyId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M12Voucher>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.VoucherId }).OnDelete(DeleteBehavior.Restrict);
    }
}
