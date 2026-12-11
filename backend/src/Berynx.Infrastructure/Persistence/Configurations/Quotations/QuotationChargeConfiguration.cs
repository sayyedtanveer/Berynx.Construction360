using Berynx.Domain.Masters;
using Berynx.Domain.Quotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Quotations;

public sealed class QuotationChargeConfiguration : IEntityTypeConfiguration<M05QuotationCharge>
{
    public void Configure(EntityTypeBuilder<M05QuotationCharge> e)
    {
        e.ToTable("m05_quotation_charge", table =>
        {
            table.HasCheckConstraint("CK_m05_quotation_charge_values",
                "\"Amount\" >= 0 AND \"TaxRatePercent\" >= 0 AND \"TaxAmount\" >= 0 AND \"Total\" >= 0");
        });
        e.HasKey(x => new { x.TenantId, x.ChargeId });
        e.Property(x => x.Description).HasMaxLength(200);
        e.Property(x => x.Amount).HasPrecision(18, 2);
        e.Property(x => x.TaxRatePercent).HasPrecision(7, 4);
        e.Property(x => x.CgstAmount).HasPrecision(18, 2);
        e.Property(x => x.SgstAmount).HasPrecision(18, 2);
        e.Property(x => x.IgstAmount).HasPrecision(18, 2);
        e.Property(x => x.TaxAmount).HasPrecision(18, 2);
        e.Property(x => x.Total).HasPrecision(18, 2);
        e.Property(x => x.TaxTreatmentSnapshotJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.QuotationId });
        e.HasOne<M05Quotation>().WithMany().HasForeignKey(x => new { x.TenantId, x.QuotationId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03ChargeType>().WithMany().HasForeignKey(x => new { x.TenantId, x.ChargeTypeId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
