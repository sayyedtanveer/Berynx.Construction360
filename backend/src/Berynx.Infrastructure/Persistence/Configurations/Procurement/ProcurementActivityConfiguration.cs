using Berynx.Domain.Procurement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Procurement;

public sealed class ProcurementActivityConfiguration : IEntityTypeConfiguration<M07Activity>
{
    public void Configure(EntityTypeBuilder<M07Activity> e)
    {
        e.ToTable("m07_activity");
        e.HasKey(x => new { x.TenantId, x.ActivityId });
        e.Property(x => x.EntityType).HasMaxLength(40);
        e.Property(x => x.Action).HasMaxLength(48);
        e.Property(x => x.DetailJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.EntityType, x.EntityId, x.At });
    }
}
