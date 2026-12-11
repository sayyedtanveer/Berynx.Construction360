using Berynx.Domain.Masters;
using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.SalesOrders;

public sealed class DeliveryScheduleConfiguration : IEntityTypeConfiguration<M06DeliverySchedule>
{
    public void Configure(EntityTypeBuilder<M06DeliverySchedule> e)
    {
        e.ToTable("m06_delivery_schedule", table =>
        {
            table.HasCheckConstraint("CK_m06_delivery_schedule_quantity", "\"Quantity\" > 0");
            table.HasCheckConstraint("CK_m06_delivery_schedule_status",
                "\"Status\" IN ('Pending approval','Planned','Released','Cancelled')");
        });
        e.HasKey(x => new { x.TenantId, x.ScheduleId });
        e.Property(x => x.Quantity).HasPrecision(18, 3);
        e.Property(x => x.TimeWindow).HasMaxLength(80);
        e.Property(x => x.OperationalNotes).HasMaxLength(2000);
        e.Property(x => x.Status).HasMaxLength(16);
        e.HasIndex(x => new { x.TenantId, x.SalesOrderId, x.DeliveryDate });
        e.HasOne<M06SalesOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.SalesOrderId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M06SalesOrderLine>().WithMany().HasForeignKey(x => new { x.TenantId, x.SalesOrderLineId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Site>().WithMany().HasForeignKey(x => new { x.TenantId, x.SiteId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Plant>().WithMany().HasForeignKey(x => new { x.TenantId, x.PreferredPlantId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
