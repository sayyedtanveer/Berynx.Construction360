namespace Berynx.Domain.Accounting.Policies;

public static class PeriodLockPolicy
{
    public static bool IsPeriodLocked(DateOnly date, IEnumerable<M12FinancialPeriod> periods) =>
        periods.Any(x => x.IsLocked && x.PeriodStart <= date && x.PeriodEnd >= date);
}
