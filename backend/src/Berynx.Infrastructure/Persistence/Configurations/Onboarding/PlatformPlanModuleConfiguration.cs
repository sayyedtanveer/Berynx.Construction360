using Berynx.Domain.Onboarding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Onboarding;

public sealed class PlatformPlanModuleConfiguration : IEntityTypeConfiguration<PlatformPlanModule>
{
    public void Configure(EntityTypeBuilder<PlatformPlanModule> e)
    {
        e.ToTable("platform_plan_module");
        e.HasKey(x => new { x.PlanCode, x.ModuleCode });
        e.HasOne<PlatformPlan>().WithMany().HasForeignKey(x => x.PlanCode)
            .OnDelete(DeleteBehavior.Cascade);
        e.HasOne<PlatformModule>().WithMany().HasForeignKey(x => x.ModuleCode)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
