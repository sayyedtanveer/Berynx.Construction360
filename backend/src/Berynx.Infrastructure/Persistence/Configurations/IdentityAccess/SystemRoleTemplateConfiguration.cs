using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class SystemRoleTemplateConfiguration : IEntityTypeConfiguration<M02SystemRoleTemplate>
{
    public void Configure(EntityTypeBuilder<M02SystemRoleTemplate> e)
    {
        e.ToTable("m02_system_role_template");
        e.HasKey(x => x.RoleKey);
    }
}
