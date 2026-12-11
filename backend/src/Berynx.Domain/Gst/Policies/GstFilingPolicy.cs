using System.ComponentModel.DataAnnotations;
using Berynx.Domain.Onboarding;

namespace Berynx.Domain.Gst.Policies;

public static class GstFilingPolicy
{
    public static IEnumerable<string> InvoiceErrors(string number, string customerGstin, string placeOfSupply,
        string eInvoiceStatus, string? irn)
    {
        if (string.IsNullOrWhiteSpace(customerGstin)) yield return "Missing customer GSTIN";
        else if (!ValidGstin(customerGstin)) yield return "Invalid customer GSTIN";
        if (string.IsNullOrWhiteSpace(placeOfSupply)) yield return "Missing place of supply";
        if (string.IsNullOrWhiteSpace(number) || number.Length > 16) yield return "Invoice number invalid";
        if (eInvoiceStatus == "Required" && string.IsNullOrWhiteSpace(irn)) yield return "Required IRN missing";
    }

    private static bool ValidGstin(string gstin)
    {
        try
        {
            SetupRules.Gstin(gstin);
            return true;
        }
        catch (ValidationException)
        {
            return false;
        }
    }

    public static DateOnly MonthEnd(DateOnly monthStart)
    {
        if (monthStart.Day != 1) throw new ArgumentException("GST period must start on the first day of a month.");
        return monthStart.AddMonths(1).AddDays(-1);
    }

    public static void RequireReadyToFile(int blockingErrors)
    {
        if (blockingErrors > 0)
            throw new InvalidOperationException("GST filing is blocked while export errors remain.");
    }

    public static int ReadinessPercent(int totalChecks, int passedChecks) =>
        totalChecks <= 0 ? 100 : (int)Math.Round(Math.Clamp(passedChecks, 0, totalChecks) * 100m / totalChecks,
            MidpointRounding.AwayFromZero);
}
