using Berynx.Domain.Masters;
using Berynx.Domain.Procurement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Procurement;

public sealed class SupplierOfferConfiguration : IEntityTypeConfiguration<M07SupplierOffer>
{
    public void Configure(EntityTypeBuilder<M07SupplierOffer> e)
    {
        e.ToTable("m07_supplier_offer", table =>
        {
            table.HasCheckConstraint("CK_m07_supplier_offer_dates", "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" >= \"EffectiveFrom\"");
            table.HasCheckConstraint("CK_m07_supplier_offer_base_amounts",
                "\"Rate\" >= 0 AND \"MinimumQuantity\" >= 0 AND \"LeadTimeDays\" >= 0");
        });
        e.HasKey(x => new { x.TenantId, x.OfferId });
        e.HasIndex(x => new { x.TenantId, x.BranchId, x.ProductId, x.SupplierPartyId, x.PlantId, x.PurchaseUnitCode, x.EffectiveFrom });
        e.HasIndex(x => new { x.TenantId, x.BranchId, x.SupplierPartyId, x.ProductId });
        e.Property(x => x.PurchaseUnitCode).HasMaxLength(16);
        e.Property(x => x.PaymentTerms).HasMaxLength(1000);
        e.Property(x => x.ServiceArea).HasMaxLength(160);
        e.Property(x => x.Availability).HasMaxLength(16);
        e.Property(x => x.Rate).HasPrecision(18, 4);
        e.Property(x => x.MinimumQuantity).HasPrecision(18, 4);
        e.Property(x => x.Discount).HasPrecision(18, 2);
        e.Property(x => x.Freight).HasPrecision(18, 2);
        e.Property(x => x.Loading).HasPrecision(18, 2);
        e.Property(x => x.Unloading).HasPrecision(18, 2);
        e.Property(x => x.Pumping).HasPrecision(18, 2);
        e.Property(x => x.OtherCharges).HasPrecision(18, 2);
        e.Property(x => x.Tax).HasPrecision(18, 2);
        e.Property(x => x.RecoverableTax).HasPrecision(18, 2);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierPartyId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Plant>().WithMany().HasForeignKey(x => new { x.TenantId, x.PlantId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Unit>().WithMany().HasForeignKey(x => new { x.TenantId, UnitCode = x.PurchaseUnitCode }).OnDelete(DeleteBehavior.Restrict);
    }
}
