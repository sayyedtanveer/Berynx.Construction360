using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class PartyRoleConfiguration : IEntityTypeConfiguration<M03PartyRole>
{
    public void Configure(EntityTypeBuilder<M03PartyRole> e)
    {
        e.ToTable("m03_party_role");
        e.HasKey(x => new { x.TenantId, x.PartyId, x.RoleCode });
        e.Property(x => x.RoleCode).HasMaxLength(32);
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, x.PartyId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
