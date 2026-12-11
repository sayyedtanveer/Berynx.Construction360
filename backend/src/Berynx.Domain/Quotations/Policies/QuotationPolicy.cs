using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;

namespace Berynx.Domain.Quotations.Policies;

public static class QuotationPolicy
{
    public static void ValidateHeaderAndLines(
        Guid customerPartyId,
        string priceBasis,
        DateOnly validUntil,
        string deliveryTerms,
        string termsAndConditions,
        string? internalNotes,
        int lineCount,
        int chargeCount,
        IEnumerable<(decimal Quantity, decimal DiscountPercent, string UnitCode)> lines)
    {
        if (customerPartyId == Guid.Empty || lineCount is 0 or > 100)
            throw new ValidationException("Choose a customer and add between one and 100 product lines.");
        if (chargeCount > 100)
            throw new ValidationException("Quotation charges are invalid.");
        if (priceBasis is not ("ExPlant" or "Delivered" or "Site"))
            throw new ValidationException("Choose ExPlant, Delivered or Site price basis.");
        if (validUntil < DateOnly.FromDateTime(DateTime.UtcNow) ||
            validUntil > DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1)))
            throw new ValidationException("Validity date must be between today and one year from today.");
        if (string.IsNullOrWhiteSpace(deliveryTerms) || deliveryTerms.Length > 2000 ||
            string.IsNullOrWhiteSpace(termsAndConditions) || termsAndConditions.Length > 8000 ||
            internalNotes?.Length > 4000)
            throw new ValidationException("Delivery terms, quotation terms and internal notes are invalid.");
        foreach (var line in lines)
        {
            if (line.Quantity <= 0 || decimal.Round(line.Quantity, 3) != line.Quantity ||
                line.DiscountPercent is < 0 or > 100 || decimal.Round(line.DiscountPercent, 4) != line.DiscountPercent ||
                string.IsNullOrWhiteSpace(line.UnitCode) || line.UnitCode.Length > 16)
                throw new ValidationException("Line quantity, UOM or discount is invalid.");
        }
    }

    public static decimal GrossAmount(this M05QuotationLine line) => line.TaxableAmount + line.DiscountAmount();

    public static decimal DiscountAmount(this M05QuotationLine line) =>
        decimal.Round(line.Quantity * line.Rate * line.DiscountPercent / 100m, 2, MidpointRounding.AwayFromZero);

    public static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
}
