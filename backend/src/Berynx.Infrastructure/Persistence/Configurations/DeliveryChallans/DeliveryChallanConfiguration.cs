using Berynx.Domain.Delivery;
using Berynx.Domain.DeliveryChallans;
using Berynx.Domain.Masters;
using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.DeliveryChallans;

public sealed class DeliveryChallanConfiguration : IEntityTypeConfiguration<M09DeliveryChallan>
{
    public void Configure(EntityTypeBuilder<M09DeliveryChallan> e)
    {
        e.ToTable("m09_delivery_challan", table =>
        {
            table.HasCheckConstraint("CK_m09_delivery_challan_quantities",
                "\"DeliveredQuantity\" > 0 AND \"ReturnedQuantity\" >= 0 AND \"UnitRateSnapshot\" >= 0 AND \"DeliveredValueSnapshot\" >= 0");
        });
        e.HasKey(x => new { x.TenantId, x.ChallanId });
        e.Property(x => x.Number).HasMaxLength(48);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.CustomerNameSnapshot).HasMaxLength(240);
        e.Property(x => x.SiteAddressSnapshot).HasMaxLength(1000);
        e.Property(x => x.OrderNumberSnapshot).HasMaxLength(48);
        e.Property(x => x.CustomerPoNumberSnapshot).HasMaxLength(80);
        e.Property(x => x.ProductNameSnapshot).HasMaxLength(240);
        e.Property(x => x.UnitCodeSnapshot).HasMaxLength(24);
        e.Property(x => x.DeliveredQuantity).HasPrecision(18, 3);
        e.Property(x => x.ReturnedQuantity).HasPrecision(18, 3);
        e.Property(x => x.UnitRateSnapshot).HasPrecision(18, 4);
        e.Property(x => x.TaxPercentSnapshot).HasPrecision(7, 4);
        e.Property(x => x.DeliveredValueSnapshot).HasPrecision(18, 2);
        e.Property(x => x.VehicleNumberSnapshot).HasMaxLength(32);
        e.Property(x => x.DriverNameSnapshot).HasMaxLength(160);
        e.Property(x => x.PlantNameSnapshot).HasMaxLength(160);
        e.Property(x => x.BatchSlipNumber).HasMaxLength(80);
        e.Property(x => x.ReceiverName).HasMaxLength(160);
        e.Property(x => x.ReceiverMobile).HasMaxLength(24);
        e.Property(x => x.EvidenceState).HasMaxLength(24);
        e.Property(x => x.SignatureReference).HasMaxLength(500);
        e.Property(x => x.PhotoReference).HasMaxLength(500);
        e.Property(x => x.EwayBillNumber).HasMaxLength(32);
        e.Property(x => x.Remarks).HasMaxLength(2000);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.TripId }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.BranchId, x.ChallanDate, x.Number }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.Status, x.ChallanDate });
        e.HasOne<M08Trip>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.TripId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M08Pour>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.PourId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M06SalesOrder>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.SalesOrderId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M06SalesOrderLine>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.SalesOrderLineId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Party>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.CustomerPartyId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Product>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Site>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.SiteId }).OnDelete(DeleteBehavior.Restrict);
    }
}
