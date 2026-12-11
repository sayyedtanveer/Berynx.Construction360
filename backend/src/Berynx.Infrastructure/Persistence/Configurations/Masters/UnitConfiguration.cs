using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class UnitConfiguration : IEntityTypeConfiguration<M03Unit>
{
    public void Configure(EntityTypeBuilder<M03Unit> e)
    {
        e.ToTable("m03_unit");
        e.HasKey(x => new { x.TenantId, x.UnitCode });
        e.Property(x => x.Version).IsConcurrencyToken();
        e.Property(x => x.UnitCode).HasMaxLength(16);
        e.Property(x => x.Name).HasMaxLength(80);
        e.Property(x => x.Symbol).HasMaxLength(16);
    }
}
