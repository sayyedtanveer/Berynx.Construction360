using Berynx.Domain.Invoicing;
using Berynx.Domain.Masters;
using Berynx.Domain.Receivables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Receivables;

public sealed class PromiseToPayConfiguration : IEntityTypeConfiguration<M11PromiseToPay>
{
    public void Configure(EntityTypeBuilder<M11PromiseToPay> e)
    {
        e.ToTable("m11_promise_to_pay", table =>
            table.HasCheckConstraint("CK_m11_promise_amount", "\"Amount\" > 0"));
        e.HasKey(x => new { x.TenantId, x.PromiseId });
        e.Property(x => x.Amount).HasPrecision(18, 2);
        e.Property(x => x.Outcome).HasMaxLength(24);
        e.Property(x => x.Notes).HasMaxLength(1000);
        e.HasIndex(x => new { x.TenantId, x.BranchId, x.PromiseDate, x.Outcome });
        e.HasOne<M03Party>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.CustomerPartyId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M10Invoice>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.InvoiceId }).OnDelete(DeleteBehavior.Restrict);
    }
}
