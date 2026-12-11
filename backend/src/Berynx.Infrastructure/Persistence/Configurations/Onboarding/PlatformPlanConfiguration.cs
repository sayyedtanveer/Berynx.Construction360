using Berynx.Domain.Onboarding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Onboarding;

public sealed class PlatformPlanConfiguration : IEntityTypeConfiguration<PlatformPlan>
{
    public void Configure(EntityTypeBuilder<PlatformPlan> e)
    {
        e.ToTable("platform_plan", table =>
            table.HasCheckConstraint("CK_platform_plan_quotas",
                "\"MaxUsers\" > 0 AND \"MaxStorageBytes\" > 0 AND \"MaxDocumentsPerMonth\" > 0 AND \"MaxMessagesPerMonth\" > 0 AND \"MaxApiRequestsPerMonth\" > 0 AND \"TrialDays\" > 0 AND \"GracePeriodDays\" >= 0 AND (\"PriceAmount\" IS NULL OR \"PriceAmount\" >= 0)"));
        e.HasKey(x => x.PlanCode);
        e.Property(x => x.PlanCode).HasMaxLength(48);
        e.Property(x => x.Name).HasMaxLength(120);
        e.Property(x => x.Description).HasMaxLength(1000);
        e.Property(x => x.Currency).HasMaxLength(3);
        e.Property(x => x.PriceAmount).HasPrecision(18, 2);
        e.Property(x => x.Version).IsConcurrencyToken();
    }
}
