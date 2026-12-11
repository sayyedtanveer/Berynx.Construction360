using Berynx.Domain.Delivery;
using Berynx.Domain.Masters;
using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Delivery;

public sealed class PourConfiguration : IEntityTypeConfiguration<M08Pour>
{
    public void Configure(EntityTypeBuilder<M08Pour> e)
    {
        e.ToTable("m08_pour", table =>
        {
            table.HasCheckConstraint("CK_m08_pour_quantities",
                "\"ScheduledQuantity\" > 0 AND \"DeliveredQuantity\" >= 0 AND \"ReturnedQuantity\" >= 0 AND \"PumpQuantity\" >= 0");
            table.HasCheckConstraint("CK_m08_pour_window", "\"WindowEnd\" > \"WindowStart\"");
        });
        e.HasKey(x => new { x.TenantId, x.PourId });
        e.Property(x => x.ProductNameSnapshot).HasMaxLength(240);
        e.Property(x => x.CustomerNameSnapshot).HasMaxLength(240);
        e.Property(x => x.SiteNameSnapshot).HasMaxLength(240);
        e.Property(x => x.ProductCategorySnapshot).HasMaxLength(40);
        e.Property(x => x.ScheduledQuantity).HasPrecision(18, 3);
        e.Property(x => x.DeliveredQuantity).HasPrecision(18, 3);
        e.Property(x => x.ReturnedQuantity).HasPrecision(18, 3);
        e.Property(x => x.Slump).HasMaxLength(40);
        e.Property(x => x.PlacementMethod).HasMaxLength(24);
        e.Property(x => x.PumpType).HasMaxLength(80);
        e.Property(x => x.PumpQuantity).HasPrecision(18, 3);
        e.Property(x => x.CustomerEngineer).HasMaxLength(120);
        e.Property(x => x.Coordinator).HasMaxLength(120);
        e.Property(x => x.SpecialInstructions).HasMaxLength(2000);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.ClosureReason).HasMaxLength(1000);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.ScheduleId }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.BranchId, x.WindowStart, x.Status });
        e.HasIndex(x => new { x.TenantId, x.PlantId, x.WindowStart, x.WindowEnd });
        e.HasOne<M06DeliverySchedule>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ScheduleId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M06SalesOrder>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.SalesOrderId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M06SalesOrderLine>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.SalesOrderLineId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Product>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Site>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.SiteId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Plant>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.PlantId }).OnDelete(DeleteBehavior.Restrict);
    }
}
