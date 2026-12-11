using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class PermissionCatalogConfiguration : IEntityTypeConfiguration<M02PermissionCatalog>
{
    public void Configure(EntityTypeBuilder<M02PermissionCatalog> e)
    {
        e.ToTable("m02_permission_catalog");
        e.HasKey(x => x.PermissionCode);
    }
}
