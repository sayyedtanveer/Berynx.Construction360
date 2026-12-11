using Berynx.Domain.Quotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Quotations;

public sealed class QuotationLinkConfiguration : IEntityTypeConfiguration<M05QuotationLink>
{
    public void Configure(EntityTypeBuilder<M05QuotationLink> e)
    {
        e.ToTable("m05_quotation_link");
        e.HasKey(x => new { x.TenantId, x.LinkId });
        e.Property(x => x.TokenHash).HasMaxLength(64);
        e.HasIndex(x => new { x.TenantId, x.TokenHash }).IsUnique();
        e.HasOne<M05Quotation>().WithMany().HasForeignKey(x => new { x.TenantId, x.QuotationId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
