namespace Berynx.Domain.Procurement.Policies;

public static class SupplierOfferComparison
{
    public static decimal ToBaseRate(decimal rate, decimal baseUnitsPerPurchaseUnit) =>
        decimal.Round(rate / baseUnitsPerPurchaseUnit, 4, MidpointRounding.AwayFromZero);

    public static bool CoversArea(string serviceArea, string? city, string? state)
    {
        if (string.IsNullOrWhiteSpace(serviceArea)) return true;
        return serviceArea.Split([',', ';'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Any(area => string.Equals(area, city, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(area, state, StringComparison.OrdinalIgnoreCase));
    }
    public sealed record Cost(decimal Material, decimal Discount, decimal Charges,
        decimal Tax, decimal RecoverableTax, decimal Landed, decimal PerPurchaseUnit);

    public static Cost? Calculate(decimal quantity, decimal rate, decimal? discount,
        decimal? freight, decimal? loading, decimal? unloading, decimal? pumping,
        decimal? otherCharges, decimal? tax, decimal? recoverableTax)
    {
        if (quantity <= 0 || rate < 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "A positive quantity and nonnegative rate are required.");

        decimal?[] amounts = [discount, freight, loading, unloading, pumping, otherCharges, tax, recoverableTax];
        if (amounts.Any(amount => amount < 0))
            throw new ArgumentException("Offer amounts must be nonnegative.");
        if (amounts.Any(amount => amount is null)) return null;

        var material = RoundMoney(quantity * rate);
        if (discount > material || recoverableTax > tax)
            throw new ArgumentException("Discount and recoverable tax must fit their source amounts.");

        var charges = freight!.Value + loading!.Value + unloading!.Value + pumping!.Value + otherCharges!.Value;
        var landed = RoundMoney(material - discount!.Value + charges + tax!.Value - recoverableTax!.Value);
        return new(material, discount.Value, charges, tax.Value, recoverableTax.Value, landed,
            decimal.Round(landed / quantity, 4, MidpointRounding.AwayFromZero));
    }

    private static decimal RoundMoney(decimal amount) => decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
}
