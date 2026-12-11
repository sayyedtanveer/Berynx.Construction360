using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class ContactConfiguration : IEntityTypeConfiguration<M03Contact>
{
    public void Configure(EntityTypeBuilder<M03Contact> e)
    {
        e.ToTable("m03_contact");
        e.HasKey(x => new { x.TenantId, x.ContactId });
        e.Property(x => x.Name).HasMaxLength(150);
        e.Property(x => x.Role).HasMaxLength(80);
        e.Property(x => x.Email).HasMaxLength(254);
        e.Property(x => x.Mobile).HasMaxLength(20);
        e.Property(x => x.ConsentSource).HasMaxLength(200);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, x.PartyId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.TenantId, x.PartyId, x.Mobile });
    }
}
