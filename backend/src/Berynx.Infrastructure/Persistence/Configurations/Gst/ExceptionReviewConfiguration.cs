using Berynx.Domain.Gst;
using Berynx.Domain.Invoicing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Gst;

public sealed class ExceptionReviewConfiguration : IEntityTypeConfiguration<M13ExceptionReview>
{
    public void Configure(EntityTypeBuilder<M13ExceptionReview> e)
    {
        e.ToTable("m13_exception_review");
        e.HasKey(x => new { x.TenantId, x.ReviewId });
        e.Property(x => x.ExceptionCode).HasMaxLength(48);
        e.Property(x => x.ReviewNote).HasMaxLength(1000);
        e.HasIndex(x => new { x.TenantId, x.PeriodStart, x.InvoiceId, x.ExceptionCode }).IsUnique();
        e.HasOne<M10Invoice>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.InvoiceId }).OnDelete(DeleteBehavior.Restrict);
    }
}
