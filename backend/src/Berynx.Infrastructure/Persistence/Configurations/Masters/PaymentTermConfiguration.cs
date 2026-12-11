using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class PaymentTermConfiguration : IEntityTypeConfiguration<M03PaymentTerm>
{
    public void Configure(EntityTypeBuilder<M03PaymentTerm> e)
    {
        e.ToTable("m03_payment_term", table =>
            table.HasCheckConstraint("ck_m03_payment_term_due_days", "\"DueDays\" >= 0"));
        e.HasKey(x => new { x.TenantId, x.PaymentTermId });
        e.Property(x => x.Name).HasMaxLength(100);
        e.Property(x => x.LedgerCode).HasMaxLength(64);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
    }
}
