using Berynx.Domain.Crm;
using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Crm;

public sealed class EnquiryLineConfiguration : IEntityTypeConfiguration<M04EnquiryLine>
{
    public void Configure(EntityTypeBuilder<M04EnquiryLine> e)
    {
        e.ToTable("m04_enquiry_line", table =>
            table.HasCheckConstraint("CK_m04_enquiry_line_quantity", "\"Quantity\" > 0"));
        e.HasKey(x => new { x.TenantId, x.LineId });
        e.Property(x => x.Quantity).HasPrecision(18, 3);
        e.Property(x => x.UnitCode).HasMaxLength(16);
        e.HasIndex(x => new { x.TenantId, x.EnquiryId });
        e.HasOne<M04Enquiry>().WithMany().HasForeignKey(x => new { x.TenantId, x.EnquiryId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
