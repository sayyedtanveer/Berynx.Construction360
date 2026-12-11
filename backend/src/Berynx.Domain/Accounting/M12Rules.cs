using Berynx.Domain.Accounting.Policies;

namespace Berynx.Domain.Accounting;

public sealed record M12LineDraft(
    string LedgerCode, Guid? PartyId, Guid? BranchId, Guid? SiteId,
    Guid? SalesOrderId, Guid? TripId, string Narration, decimal Debit, decimal Credit);

public static class M12Rules
{
    public static IReadOnlyList<M12LineDraft> ReversalLines(IEnumerable<M12VoucherLine> originalLines) =>
        VoucherPolicy.ReversalLines(originalLines);

    public static (decimal Debit, decimal Credit) ValidateBalancedVoucher(
        IReadOnlyCollection<M12LineDraft> lines) =>
        VoucherPolicy.ValidateBalancedVoucher(lines);

    public static bool IsControlAccount(string group) =>
        VoucherPolicy.IsControlAccount(group);

    public static void RequireManualAccountAllowed(string group, Guid? partyId) =>
        VoucherPolicy.RequireManualAccountAllowed(group, partyId);

    public static bool IsPeriodLocked(DateOnly date, IEnumerable<M12FinancialPeriod> periods) =>
        PeriodLockPolicy.IsPeriodLocked(date, periods);
}
