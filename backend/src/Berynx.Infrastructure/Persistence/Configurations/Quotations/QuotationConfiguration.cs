using Berynx.Domain.Crm;
using Berynx.Domain.Masters;
using Berynx.Domain.Quotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Quotations;

public sealed class QuotationConfiguration : IEntityTypeConfiguration<M05Quotation>
{
    public void Configure(EntityTypeBuilder<M05Quotation> e)
    {
        e.ToTable("m05_quotation", table =>
        {
            table.HasCheckConstraint("CK_m05_quotation_status",
                "\"Status\" IN ('Draft','Pending approval','Approved','Sent','Accepted','Rejected','Expired','Revised','Cancelled')");
            table.HasCheckConstraint("CK_m05_quotation_price_basis",
                "\"PriceBasis\" IN ('ExPlant','Delivered','Site')");
            table.HasCheckConstraint("CK_m05_quotation_amounts",
                "\"Subtotal\" >= 0 AND \"DiscountTotal\" >= 0 AND \"ChargesTotal\" >= 0 AND \"TaxTotal\" >= 0 AND \"Total\" >= 0");
            table.HasCheckConstraint("CK_m05_quotation_revision",
                "\"RevisionNumber\" > 0");
        });
        e.HasKey(x => new { x.TenantId, x.QuotationId });
        e.Property(x => x.Number).HasMaxLength(32);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.PriceBasis).HasMaxLength(16);
        e.Property(x => x.DeliveryTerms).HasMaxLength(2000);
        e.Property(x => x.TermsAndConditions).HasMaxLength(8000);
        e.Property(x => x.InternalNotes).HasMaxLength(4000);
        e.Property(x => x.PlaceOfSupplyStateCode).HasMaxLength(2);
        e.Property(x => x.CompanyLegalNameSnapshot).HasMaxLength(200);
        e.Property(x => x.SellerGstinSnapshot).HasMaxLength(15);
        e.Property(x => x.CustomerNameSnapshot).HasMaxLength(200);
        e.Property(x => x.CustomerGstinSnapshot).HasMaxLength(15);
        e.Property(x => x.CustomerAddressSnapshot).HasMaxLength(2000);
        e.Property(x => x.SiteAddressSnapshot).HasMaxLength(2000);
        e.Property(x => x.CreditStatus).HasMaxLength(24);
        e.Property(x => x.CostStatus).HasMaxLength(24);
        e.Property(x => x.Subtotal).HasPrecision(18, 2);
        e.Property(x => x.DiscountTotal).HasPrecision(18, 2);
        e.Property(x => x.ChargesTotal).HasPrecision(18, 2);
        e.Property(x => x.TaxTotal).HasPrecision(18, 2);
        e.Property(x => x.Total).HasPrecision(18, 2);
        e.Property(x => x.MarginPercent).HasPrecision(7, 4);
        e.Property(x => x.CreditSnapshotJson).HasColumnType("jsonb");
        e.Property(x => x.ApprovalSnapshotJson).HasColumnType("jsonb");
        e.Property(x => x.RateComparisonJson).HasColumnType("jsonb");
        e.Property(x => x.IdempotencyKey).HasMaxLength(80);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.SeriesId, x.RevisionNumber }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique()
            .HasFilter("\"Number\" IS NOT NULL");
        e.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique()
            .HasFilter("\"IdempotencyKey\" <> ''");
        e.HasIndex(x => new { x.TenantId, x.CustomerPartyId, x.Status, x.CreatedAt });
        e.HasIndex(x => new { x.TenantId, x.SalespersonUserId, x.Status, x.BranchId });
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerPartyId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Site>().WithMany().HasForeignKey(x => new { x.TenantId, x.SiteId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Contact>().WithMany().HasForeignKey(x => new { x.TenantId, x.ContactId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M04Enquiry>().WithMany().HasForeignKey(x => new { x.TenantId, x.SourceEnquiryId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
