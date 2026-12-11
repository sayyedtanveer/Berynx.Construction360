using Berynx.Domain.Crm;
using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Crm;

public sealed class EnquiryConfiguration : IEntityTypeConfiguration<M04Enquiry>
{
    public void Configure(EntityTypeBuilder<M04Enquiry> e)
    {
        e.ToTable("m04_enquiry", table =>
        {
            table.HasCheckConstraint("CK_m04_enquiry_status",
                "\"Status\" IN ('New','Contacted','Follow-up','Quotation Sent','Negotiation','Won','Lost','On hold')");
            table.HasCheckConstraint("CK_m04_enquiry_open_followup",
                "\"Status\" IN ('Won','Lost') OR \"NextActionAt\" IS NOT NULL");
            table.HasCheckConstraint("CK_m04_enquiry_won_order",
                "\"Status\" <> 'Won' OR \"LinkedSalesOrderId\" IS NOT NULL");
            table.HasCheckConstraint("CK_m04_enquiry_source",
                "\"Source\" IN ('Phone','WalkIn','WhatsApp','Referral','SiteVisit','Website','Campaign','Repeat')");
        });
        e.HasKey(x => new { x.TenantId, x.EnquiryId });
        e.Property(x => x.Number).HasMaxLength(32);
        e.Property(x => x.Source).HasMaxLength(24);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.Priority).HasMaxLength(16);
        e.Property(x => x.LostReason).HasMaxLength(24);
        e.Property(x => x.Notes).HasMaxLength(4000);
        e.Property(x => x.IdempotencyKey).HasMaxLength(80);
        e.Property(x => x.ExpectedValue).HasPrecision(18, 2);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique()
            .HasFilter("\"IdempotencyKey\" <> ''");
        e.HasIndex(x => new { x.TenantId, x.Status, x.NextActionAt });
        e.HasIndex(x => new { x.TenantId, x.OwnerUserId, x.Status, x.BranchId });
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerPartyId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Site>().WithMany().HasForeignKey(x => new { x.TenantId, x.SiteId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Contact>().WithMany().HasForeignKey(x => new { x.TenantId, x.ContactId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
