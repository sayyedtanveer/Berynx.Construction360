namespace Berynx.Domain.Procurement.Policies;

public static class SupplierSettlementPolicy
{
    public static decimal CalculateWithholding(SupplierWithholdingRule rule, decimal grossAmount)
    {
        var amount = rule.Basis switch
        {
            "Exempt" when rule.RatePercent == 0 && rule.Threshold == 0 => 0,
            "GrossAbovePaymentThreshold" when rule.Threshold >= 0 && rule.RatePercent is > 0 and < 100 =>
                grossAmount > rule.Threshold ? TdsAmount(grossAmount, rule.RatePercent) : 0,
            _ => throw new InvalidOperationException("The approved withholding rule has an unsupported basis or invalid values.")
        };
        if (amount >= grossAmount)
            throw new InvalidOperationException("The resulting supplier payment must have a positive cash or bank amount.");
        return amount;
    }

    public static string? MsmeAgeBand(int daysFromInvoice) => daysFromInvoice switch
    {
        >= 45 => "Breach",
        >= 40 => "Red",
        > 30 => "Amber",
        _ => null
    };

    public static decimal RemainingAcceptedQuantity(decimal received, decimal damaged, decimal shortQuantity, decimal alreadyBilled)
    {
        if (received < 0 || damaged < 0 || shortQuantity < 0 || alreadyBilled < 0 || damaged + shortQuantity > received)
            throw new InvalidOperationException("Receipt or billing quantities are inconsistent.");
        return Math.Max(0, received - damaged - shortQuantity - alreadyBilled);
    }

    public static (decimal Cgst, decimal Sgst, decimal Igst) SupplierInvoiceTax(
        decimal taxableAmount, decimal configuredRate, bool interstate)
    {
        if (taxableAmount < 0 || configuredRate is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(configuredRate));
        decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
        if (interstate) return (0, 0, Round(taxableAmount * configuredRate / 100m));
        var local = Round(taxableAmount * configuredRate / 200m);
        return (local, local, 0);
    }

    public static decimal TdsAmount(decimal taxableAmount, decimal ratePercent)
    {
        if (taxableAmount < 0 || ratePercent is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(taxableAmount));
        return decimal.Round(taxableAmount * ratePercent / 100m, 2, MidpointRounding.AwayFromZero);
    }

    public static decimal NetSupplierPayment(decimal grossAmount, decimal tdsAmount, decimal bankCharges)
    {
        if (grossAmount <= 0 || tdsAmount < 0 || bankCharges < 0 || tdsAmount + bankCharges > grossAmount)
            throw new InvalidOperationException("Supplier payment deductions cannot exceed the gross amount.");
        return decimal.Round(grossAmount - tdsAmount - bankCharges, 2, MidpointRounding.AwayFromZero);
    }

    public static void ValidatePaymentAllocations(decimal grossAmount, decimal tdsAmount,
        decimal bankCharges, IEnumerable<decimal> allocations)
    {
        var allocationTotal = allocations.Sum();
        if (allocationTotal < 0 || allocationTotal > grossAmount - tdsAmount)
            throw new InvalidOperationException("Supplier payment allocations exceed the net payable amount.");
        _ = NetSupplierPayment(grossAmount, tdsAmount, bankCharges);
    }

    public static void ValidateInvoiceQuantity(decimal invoiceQuantity, decimal receivedQuantity,
        decimal tolerancePercent)
    {
        if (invoiceQuantity <= 0 || receivedQuantity < 0 || tolerancePercent is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(invoiceQuantity));
        if (invoiceQuantity > decimal.Round(receivedQuantity * (1m + tolerancePercent / 100m),
                3, MidpointRounding.AwayFromZero))
            throw new InvalidOperationException("Supplier invoice quantity exceeds received quantity tolerance.");
    }
}
