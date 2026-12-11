using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class PartyConfiguration : IEntityTypeConfiguration<M03Party>
{
    public void Configure(EntityTypeBuilder<M03Party> e)
    {
        e.ToTable("m03_party");
        e.HasKey(x => new { x.TenantId, x.PartyId });
        e.Property(x => x.LegalName).HasMaxLength(200);
        e.Property(x => x.TradeName).HasMaxLength(200);
        e.Property(x => x.PartyType).HasMaxLength(32);
        e.Property(x => x.Gstin).HasMaxLength(15);
        e.Property(x => x.Pan).HasMaxLength(10);
        e.Property(x => x.CustomerCategory).HasMaxLength(80);
        e.Property(x => x.City).HasMaxLength(100);
        e.Property(x => x.StateCode).HasMaxLength(2);
        e.Property(x => x.BillingMode).HasMaxLength(24);
        e.Property(x => x.CustomerGroup).HasMaxLength(100);
        e.Property(x => x.TagsJson).HasColumnType("jsonb");
        e.Property(x => x.CreditLimit).HasPrecision(18, 2);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.Gstin });
        e.HasIndex(x => new { x.TenantId, x.Pan });
        e.HasIndex(x => new { x.TenantId, x.LegalName, x.City });
        e.HasOne<M03PaymentTerm>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentTermId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03PriceList>().WithMany().HasForeignKey(x => new { x.TenantId, x.DefaultPriceListId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, UserId = x.SalespersonUserId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.TenantId, x.SalespersonUserId });
    }
}
