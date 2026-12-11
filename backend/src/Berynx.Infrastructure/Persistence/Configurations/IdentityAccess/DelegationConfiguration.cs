using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class DelegationConfiguration : IEntityTypeConfiguration<M02Delegation>
{
    public void Configure(EntityTypeBuilder<M02Delegation> e)
    {
        e.ToTable("m02_delegation");
        e.HasKey(x => new { x.TenantId, x.DelegationId });
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.DelegatorUserId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.DelegateUserId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
