using Berynx.Domain.Accounting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Accounting;

public sealed class FinancialPeriodConfiguration : IEntityTypeConfiguration<M12FinancialPeriod>
{
    public void Configure(EntityTypeBuilder<M12FinancialPeriod> e)
    {
        e.ToTable("m12_financial_period", table =>
            table.HasCheckConstraint("CK_m12_financial_period_dates", "\"PeriodEnd\" >= \"PeriodStart\""));
        e.HasKey(x => new { x.TenantId, x.PeriodStart });
        e.Property(x => x.LockReason).HasMaxLength(1000);
        e.HasIndex(x => new { x.TenantId, x.PeriodStart, x.PeriodEnd, x.IsLocked });
    }
}
