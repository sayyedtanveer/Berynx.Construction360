using System.ComponentModel.DataAnnotations;
using Berynx.Application.Onboarding;
using Berynx.Domain.Onboarding;
using Berynx.Infrastructure.Onboarding;
using NUnit.Framework;

namespace Berynx.UnitTests.Onboarding;

[TestFixture]
public sealed class SaaSLicensingTests
{
    [Test]
    public void Repeated_plan_assignment_is_unchanged_only_when_the_term_and_module_sets_match()
    {
        var start = new DateTimeOffset(2026, 12, 1, 8, 0, 15, TimeSpan.Zero);
        var end = start.AddMonths(1);
        var current = new TenantSubscription
        {
            PlanCode = "standard", PlanVersion = 2, StartsAt = start, EndsAt = end,
            TermsSnapshot = """{"includedModules":["M01","M02"],"addOnModules":["M08","M09"]}"""
        };
        var plan = new PlatformPlan { PlanCode = "standard", Version = 2 };
        var request = new M01SubscriptionAssignment("standard", ["M09", "M08"],
            start, end, "Trial", 5, "Retried after refresh");
        Assert.Multiple(() =>
        {
            Assert.That(EfOnboardingWriteStore.MatchesSavedAssignment(current, plan, request, ["M02", "M01"], request.AddOnModules), Is.True);
            Assert.That(EfOnboardingWriteStore.MatchesSavedAssignment(current, plan, request, ["M01"], request.AddOnModules), Is.False);
            Assert.That(EfOnboardingWriteStore.MatchesSavedAssignment(current, plan, request, ["M01", "M02"], ["M08"]), Is.False);
            Assert.That(EfOnboardingWriteStore.MatchesSavedAssignment(current, plan, request with { EndsAt = end.AddDays(1) },
                ["M01", "M02"], request.AddOnModules), Is.False);
        });
    }

    [TestCase("Trial", 0, "Trial")]
    [TestCase("Active", 0, "Active")]
    [TestCase("Active", 2, "Grace")]
    [TestCase("Trial", 2, "Grace")]
    [TestCase("Grace", 11, "Suspended")]
    public void EffectiveLifecycleUsesDatesAndGraceWindow(
        string state, int daysAfterEnd, string expected)
    {
        var now = DateTimeOffset.UtcNow;
        var subscription = new TenantSubscription
        {
            Status = state,
            StartsAt = now.AddDays(-20),
            EndsAt = now.AddDays(1),
            GraceEndsAt = now.AddDays(10)
        };

        Assert.That(
            SubscriptionLifecycle.EffectiveStatus(subscription, now.AddDays(daysAfterEnd)),
            Is.EqualTo(expected));
    }

    [Test]
    public void SuspendedAndCancelledDoNotBecomeActiveBecauseDatesAreExtended()
    {
        var now = DateTimeOffset.UtcNow;
        var subscription = new TenantSubscription
        {
            Status = SubscriptionLifecycle.Cancelled,
            StartsAt = now.AddDays(-10),
            EndsAt = now.AddDays(10),
            GraceEndsAt = now.AddDays(20)
        };

        Assert.That(SubscriptionLifecycle.EffectiveStatus(subscription, now), Is.EqualTo("Cancelled"));
        Assert.Throws<ValidationException>(() =>
            SubscriptionLifecycle.Transition(subscription, SubscriptionLifecycle.Active));
    }

    [Test]
    public void PlanRequiresExplicitPositiveQuotasAndConfigurableTrialTerms()
    {
        var plan = new PlatformPlan
        {
            PlanCode = "launch",
            Name = "Launch",
            MaxUsers = 20,
            MaxStorageBytes = 1_000_000,
            MaxDocumentsPerMonth = 1_000,
            MaxMessagesPerMonth = 500,
            MaxApiRequestsPerMonth = 100_000,
            TrialDays = 14,
            GracePeriodDays = 0,
            Currency = "INR"
        };

        Assert.DoesNotThrow(plan.Validate);
        plan.MaxUsers = 0;
        Assert.Throws<ValidationException>(plan.Validate);
    }
}
