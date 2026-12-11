namespace Berynx.Domain.Invoicing.Policies;

public static class InvoiceTaxPolicy
{
    public static decimal RoundOff(decimal amount) =>
        decimal.Round(amount, 0, MidpointRounding.AwayFromZero) - amount;

    public static string InvoiceType(string gstRegistrationType) => gstRegistrationType switch
    {
        "Regular" => "Tax invoice",
        "Composition" => "Bill of supply",
        _ => "Unresolved"
    };

    public static string TaxTreatment(string siteState, string branchState)
    {
        if (string.IsNullOrWhiteSpace(siteState) || string.IsNullOrWhiteSpace(branchState))
            throw new InvalidOperationException("Delivery and branch GST states are required to determine place of supply.");
        return string.Equals(siteState, branchState, StringComparison.OrdinalIgnoreCase)
            ? "CGST+SGST" : "IGST";
    }

    public static (decimal Taxable, decimal Cgst, decimal Sgst, decimal Igst, decimal Total) CalculateChargeAmounts(
        decimal amount, decimal taxPercent, string taxTreatment, string invoiceType, bool isWaived, string? waiverReason)
    {
        if (amount < 0 || taxPercent < 0)
            throw new InvalidOperationException("Charge amount and tax rate cannot be negative.");
        if (isWaived)
        {
            if (string.IsNullOrWhiteSpace(waiverReason) || waiverReason.Trim().Length > 1000)
                throw new InvalidOperationException("A waiver reason of 1–1000 characters is required when waiving a charge.");
            return (0m, 0m, 0m, 0m, 0m);
        }
        var taxable = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (taxable == 0m || invoiceType == "Bill of supply")
            return (taxable, 0m, 0m, 0m, taxable);
        var tax = decimal.Round(taxable * taxPercent / 100m, 2, MidpointRounding.AwayFromZero);
        var cgst = taxTreatment == "IGST" ? 0m : decimal.Round(tax / 2m, 2, MidpointRounding.AwayFromZero);
        var sgst = taxTreatment == "IGST" ? 0m : tax - cgst;
        var igst = taxTreatment == "IGST" ? tax : 0m;
        return (taxable, cgst, sgst, igst, taxable + tax);
    }

    public static (decimal TcsAmount, decimal TcsBase, bool Applied, bool Overridden, string Summary) CalculateTcs(
        bool tcsEnabled, decimal annualThreshold, decimal ratePercent, bool customerApplicable,
        DateOnly invoiceDate, DateOnly? exemptionValidUntil, string? exemptionReference,
        decimal priorFySales, decimal currentInvoiceValueBeforeTcs, bool? overrideApply, string? overrideReason)
    {
        if (priorFySales < 0 || currentInvoiceValueBeforeTcs < 0)
            throw new InvalidOperationException("Sales totals for TCS cannot be negative.");
        if (!tcsEnabled)
        {
            if (overrideApply == true)
                throw new InvalidOperationException("Tenant TCS setting is disabled; enable TCS in M10 settings before applying.");
            return (0m, 0m, false, false, "Tenant TCS disabled");
        }
        if (annualThreshold <= 0 || ratePercent <= 0)
            throw new InvalidOperationException("Configure positive TCS annual threshold and rate percent before billing with TCS enabled.");

        var hasValidExemption = !string.IsNullOrWhiteSpace(exemptionReference) &&
                                (!exemptionValidUntil.HasValue || exemptionValidUntil.Value >= invoiceDate);
        var defaultApply = customerApplicable && !hasValidExemption;
        var overridden = false;
        var shouldApply = defaultApply;
        if (overrideApply is { } requested && requested != defaultApply)
        {
            if (string.IsNullOrWhiteSpace(overrideReason) || overrideReason.Trim().Length > 1000)
                throw new InvalidOperationException("A reason of 1–1000 characters is required when overriding TCS applicability.");
            shouldApply = requested;
            overridden = true;
        }
        if (!shouldApply)
        {
            var reason = hasValidExemption ? "Customer TCS exemption active" : "Customer not in TCS turnover class";
            return (0m, 0m, false, overridden, reason);
        }

        var cumulativeBefore = Math.Max(0m, priorFySales - annualThreshold);
        var cumulativeAfter = Math.Max(0m, priorFySales + currentInvoiceValueBeforeTcs - annualThreshold);
        var tcsBase = Math.Max(0m, cumulativeAfter - cumulativeBefore);
        var tcsAmount = decimal.Round(tcsBase * ratePercent / 100m, 2, MidpointRounding.AwayFromZero);
        var summary = tcsAmount > 0
            ? $"TCS {ratePercent:0.##}% on ₹{tcsBase:0.00} above ₹{annualThreshold:0.00} threshold"
            : $"Cumulative FY sales ₹{priorFySales + currentInvoiceValueBeforeTcs:0.00} within ₹{annualThreshold:0.00} threshold";
        return (tcsAmount, tcsBase, tcsAmount > 0, overridden, summary);
    }
}
