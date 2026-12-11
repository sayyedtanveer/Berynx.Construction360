using Berynx.Domain.Quotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Quotations;

public sealed class QuotationActivityConfiguration : IEntityTypeConfiguration<M05QuotationActivity>
{
    public void Configure(EntityTypeBuilder<M05QuotationActivity> e)
    {
        e.ToTable("m05_quotation_activity");
        e.HasKey(x => new { x.TenantId, x.ActivityId });
        e.Property(x => x.Action).HasMaxLength(32);
        e.Property(x => x.DetailJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.QuotationId, x.At });
        e.HasOne<M05Quotation>().WithMany().HasForeignKey(x => new { x.TenantId, x.QuotationId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
