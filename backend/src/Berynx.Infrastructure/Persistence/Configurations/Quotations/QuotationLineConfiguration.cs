using Berynx.Domain.Masters;
using Berynx.Domain.Quotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Quotations;

public sealed class QuotationLineConfiguration : IEntityTypeConfiguration<M05QuotationLine>
{
    public void Configure(EntityTypeBuilder<M05QuotationLine> e)
    {
        e.ToTable("m05_quotation_line", table =>
        {
            table.HasCheckConstraint("CK_m05_quotation_line_quantity", "\"Quantity\" > 0");
            table.HasCheckConstraint("CK_m05_quotation_line_values",
                "\"Rate\" >= 0 AND \"DiscountPercent\" BETWEEN 0 AND 100 AND \"GstPercent\" >= 0 AND \"TaxableAmount\" >= 0 AND \"TaxAmount\" >= 0 AND \"Total\" >= 0");
        });
        e.HasKey(x => new { x.TenantId, x.LineId });
        e.Property(x => x.Description).HasMaxLength(500);
        e.Property(x => x.UnitCode).HasMaxLength(16);
        e.Property(x => x.RmcGrade).HasMaxLength(32);
        e.Property(x => x.RmcSlumpBand).HasMaxLength(32);
        e.Property(x => x.RmcAdmixtureCode).HasMaxLength(64);
        e.Property(x => x.RmcPumpType).HasMaxLength(32);
        e.Property(x => x.Rate).HasPrecision(18, 4);
        e.Property(x => x.Quantity).HasPrecision(18, 3);
        e.Property(x => x.DiscountPercent).HasPrecision(7, 4);
        e.Property(x => x.GstPercent).HasPrecision(7, 4);
        e.Property(x => x.TaxableAmount).HasPrecision(18, 2);
        e.Property(x => x.CgstAmount).HasPrecision(18, 2);
        e.Property(x => x.SgstAmount).HasPrecision(18, 2);
        e.Property(x => x.IgstAmount).HasPrecision(18, 2);
        e.Property(x => x.TaxAmount).HasPrecision(18, 2);
        e.Property(x => x.Total).HasPrecision(18, 2);
        e.Property(x => x.RateSource).HasMaxLength(64);
        e.Property(x => x.RmcGrade).HasMaxLength(32);
        e.Property(x => x.RmcSlumpBand).HasMaxLength(32);
        e.Property(x => x.RmcAdmixtureCode).HasMaxLength(32);
        e.Property(x => x.RmcPumpType).HasMaxLength(32);
        e.Property(x => x.TaxSnapshotJson).HasColumnType("jsonb");
        e.Property(x => x.TaxTreatmentSnapshotJson).HasColumnType("jsonb");
        e.Property(x => x.MaterialCostEstimateJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.QuotationId });
        e.HasOne<M05Quotation>().WithMany().HasForeignKey(x => new { x.TenantId, x.QuotationId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
