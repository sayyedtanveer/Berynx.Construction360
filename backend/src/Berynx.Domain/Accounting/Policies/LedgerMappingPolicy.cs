namespace Berynx.Domain.Accounting;

public static class M12LedgerMappingRules
{
    public static bool Overlaps(DateOnly firstStart, DateOnly? firstEnd, DateOnly secondStart, DateOnly? secondEnd) =>
        (!firstEnd.HasValue || firstEnd.Value >= secondStart) &&
        (!secondEnd.HasValue || secondEnd.Value >= firstStart);

    public static void RequireLedgerGroup(string mappingCode, string group)
    {
        var value = group.ToLowerInvariant();
        var valid = mappingCode switch
        {
            M12MappingCodes.Receivables or M12MappingCodes.TdsReceivable => value.Contains("asset") || value.Contains("debtor") || value.Contains("receivable"),
            M12MappingCodes.Revenue => value.Contains("income") || value.Contains("revenue"),
            M12MappingCodes.Purchases => value.Contains("expense") || value.Contains("purchase"),
            M12MappingCodes.Payables => value.Contains("liabilit") || value.Contains("creditor") || value.Contains("payable"),
            M12MappingCodes.InputCgst or M12MappingCodes.InputSgst or M12MappingCodes.InputIgst => value.Contains("asset") || value.Contains("receivable"),
            M12MappingCodes.OutputCgst or M12MappingCodes.OutputSgst or M12MappingCodes.OutputIgst or
                M12MappingCodes.TcsPayable or M12MappingCodes.TdsPayable => value.Contains("liabilit") || value.Contains("tax"),
            M12MappingCodes.ReceiptCash or M12MappingCodes.ReceiptBank or M12MappingCodes.ReceiptUpi or M12MappingCodes.ReceiptCheque or M12MappingCodes.ReceiptAdjustment => value.Contains("asset") || value.Contains("cash") || value.Contains("bank"),
            M12MappingCodes.CustomerAdvances => value.Contains("liabilit") || value.Contains("payable"),
            M12MappingCodes.BankCharges or M12MappingCodes.BadDebtsNoGstAdjustment => value.Contains("expense"),
            M12MappingCodes.RoundOff => value.Contains("income") || value.Contains("expense"),
            _ => false
        };
        if (!valid) throw new InvalidOperationException($"Ledger group '{group}' is not valid for mapping role '{mappingCode}'.");
    }

    public static void RequireValidRange(string mappingCode, DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        if (!M12MappingCodes.All.Contains(mappingCode, StringComparer.Ordinal) ||
            effectiveFrom == default || effectiveTo < effectiveFrom)
            throw new InvalidOperationException("Mapping role and effective-date range must be valid.");
    }
}
