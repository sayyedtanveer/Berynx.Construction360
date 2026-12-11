using System.ComponentModel.DataAnnotations;

namespace Berynx.Domain.Crm.Policies;

public static class EnquiryWorkflowPolicy
{
    public const long MaximumExpectedValue = 9_999_999_999_999_999;

    public static readonly string[] Sources =
        ["Phone", "WalkIn", "WhatsApp", "Referral", "SiteVisit", "Website", "Campaign", "Repeat"];

    public static readonly string[] LostReasons =
        ["Price", "Competitor", "Credit", "Timing", "Quality", "NoResponse", "Other"];

    public static readonly string[] OpenStatuses =
        ["New", "Contacted", "Follow-up", "Quotation Sent", "Negotiation", "On hold"];

    public static bool IsAllowedTransition(string current, string next) =>
        (current, next) switch
        {
            ("New", "Contacted" or "On hold" or "Lost" or "Won") => true,
            ("Contacted", "Follow-up" or "Quotation Sent" or "Negotiation" or "On hold" or "Lost" or "Won") => true,
            ("Follow-up", "Contacted" or "Quotation Sent" or "Negotiation" or "On hold" or "Lost" or "Won") => true,
            ("Quotation Sent", "Negotiation" or "On hold" or "Lost" or "Won") => true,
            ("Negotiation", "Quotation Sent" or "On hold" or "Lost" or "Won") => true,
            ("On hold", "New" or "Contacted" or "Follow-up" or "Quotation Sent" or "Negotiation" or "Lost" or "Won") => true,
            _ => false
        };

    public static void ValidateEnquiryInput(
        string source,
        string priority,
        decimal? expectedValue,
        string notes,
        DateTimeOffset? nextActionAt,
        int lineCount)
    {
        if (!Sources.Contains(source))
            throw new ValidationException("Choose a valid enquiry source.");
        if (priority is not ("Low" or "Normal" or "High" or "Urgent"))
            throw new ValidationException("Choose a valid priority.");
        if (expectedValue is < 0 or > MaximumExpectedValue ||
            expectedValue is { } value && decimal.Round(value, 2) != value)
            throw new ValidationException("Expected value must be non-negative and fit currency precision.");
        if (string.IsNullOrWhiteSpace(notes) || notes.Length > 4000)
            throw new ValidationException("Add a brief enquiry note up to 4,000 characters.");
        if (nextActionAt is null)
            throw new ValidationException("Every open enquiry requires a next-action date.");
        if (lineCount is <= 0 or > 100)
            throw new ValidationException("Add between one and 100 product lines.");
    }

    public static void ValidateAssignmentRule(string source, string? regionStateCode, int priority)
    {
        if (!Sources.Contains(source) || priority < 0 ||
            regionStateCode is { Length: > 0 } state && state.Length != 2)
            throw new ValidationException("Enter a valid source, optional two-character region and non-negative priority.");
    }

    public static string? NormalizeRegion(string? region) =>
        string.IsNullOrWhiteSpace(region) ? null : region.Trim().ToUpperInvariant();

    public static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
