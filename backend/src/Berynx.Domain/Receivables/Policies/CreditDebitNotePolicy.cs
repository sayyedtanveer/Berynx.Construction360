namespace Berynx.Domain.Receivables.Policies;

public static class CreditDebitNotePolicy
{
    public static (decimal Taxable, decimal Cgst, decimal Sgst, decimal Igst, decimal RoundOff, decimal Total)
        CalculateNoteAmounts(decimal taxableAmount, decimal taxPercent, string taxTreatment)
    {
        if (taxableAmount <= 0 || taxPercent < 0)
            throw new InvalidOperationException("Note taxable amount must be positive and tax percent non-negative.");
        var taxable = decimal.Round(taxableAmount, 2, MidpointRounding.AwayFromZero);
        decimal cgst = 0m, sgst = 0m, igst = 0m;
        if (taxTreatment != "Exempt" && taxPercent > 0)
        {
            var tax = decimal.Round(taxable * taxPercent / 100m, 2, MidpointRounding.AwayFromZero);
            if (taxTreatment == "IGST")
                igst = tax;
            else
            {
                cgst = decimal.Round(tax / 2m, 2, MidpointRounding.AwayFromZero);
                sgst = tax - cgst;
            }
        }
        var preRound = taxable + cgst + sgst + igst;
        var roundOff = decimal.Round(preRound, 0, MidpointRounding.AwayFromZero) - preRound;
        return (taxable, cgst, sgst, igst, roundOff, preRound + roundOff);
    }

    public static void RequireValidNoteDraft(
        string noteType, string reasonCategory, string? reason, Guid? invoiceId,
        decimal taxableAmount, decimal taxPercent)
    {
        if (noteType is not ("CreditNote" or "DebitNote"))
            throw new InvalidOperationException("Note type must be CreditNote or DebitNote.");
        if (reasonCategory is not ("SalesReturn" or "RateDifference" or "ShortSupply" or
            "DiscountRebate" or "BillingError" or "WaitingCharge" or "BounceCharge" or "Other"))
            throw new InvalidOperationException("Choose a supported note reason category.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 1000)
            throw new InvalidOperationException("A note reason of 1–1000 characters is required.");
        if (noteType == "CreditNote" && invoiceId is null && reasonCategory != "Other")
            throw new InvalidOperationException("Credit notes must reference a posted invoice unless issued as Other standalone.");
        if (taxableAmount <= 0 || taxPercent < 0)
            throw new InvalidOperationException("Note taxable amount must be positive and tax percent non-negative.");
    }
}
