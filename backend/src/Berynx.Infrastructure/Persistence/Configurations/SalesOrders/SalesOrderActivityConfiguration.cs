using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.SalesOrders;

public sealed class SalesOrderActivityConfiguration : IEntityTypeConfiguration<M06Activity>
{
    public void Configure(EntityTypeBuilder<M06Activity> e)
    {
        e.ToTable("m06_activity");
        e.HasKey(x => new { x.TenantId, x.ActivityId });
        e.Property(x => x.Action).HasMaxLength(40);
        e.Property(x => x.DetailJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.SalesOrderId, x.At });
        e.HasOne<M06SalesOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.SalesOrderId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
