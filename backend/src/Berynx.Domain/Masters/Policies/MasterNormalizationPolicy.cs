using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Berynx.Domain.Onboarding;

namespace Berynx.Domain.Masters.Policies;

public static class MasterNormalizationPolicy
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string NormalizeGstin(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "";
        return SetupRules.Gstin(value);
    }

    public static string? NormalizePan(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var pan = value.Trim().ToUpperInvariant();
        if (!Regex.IsMatch(pan, "^[A-Z]{5}[0-9]{4}[A-Z]$"))
            throw new ValidationException("PAN must use the valid 10-character format.");
        return pan;
    }

    public static string? NormalizeMobile(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var mobile = value.Trim();
        if (!Regex.IsMatch(mobile, @"^\+[1-9][0-9]{7,14}$"))
            throw new ValidationException("Use an international phone number beginning with + and country code.");
        return mobile;
    }

    public static string NormalizeProductAttributes(string category, string json)
    {
        if (Encoding.UTF8.GetByteCount(json) > 8192)
            throw new ValidationException("Product category attributes are too large.");
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new ValidationException("Product category attributes must be a JSON object.");

        category = category.Trim();
        var allowed = category switch
        {
            "RMC" => new[] { "grade", "defaultSlump", "aggregateSize", "cementType", "admixture", "minimumLoadM3" },
            "Steel" => new[] { "brand", "grade", "diameterMm", "lengthM", "kgPerMetre" },
            "Cement" => new[] { "brand", "type", "grade", "bagWeightKg" },
            "Sand" or "Aggregate" => new[] { "materialType", "sizeMm" },
            "Other" => new[] { "specification" },
            _ => throw new ValidationException("Choose a supported product category.")
        };
        var supplied = document.RootElement.EnumerateObject().ToArray();
        if (supplied.Any(property => !allowed.Contains(property.Name, StringComparer.Ordinal)))
            throw new ValidationException($"Attributes for {category} may only include: {string.Join(", ", allowed)}.");
        if (category is "RMC" or "Steel" &&
            (!document.RootElement.TryGetProperty("grade", out var grade) ||
             grade.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(grade.GetString())))
            throw new ValidationException($"{category} products require a grade.");
        if (category == "RMC")
        {
            ValidatePositiveNumber(document.RootElement, "defaultSlump");
            ValidatePositiveNumber(document.RootElement, "aggregateSize");
            ValidatePositiveNumber(document.RootElement, "minimumLoadM3");
        }
        else if (category == "Steel")
        {
            ValidatePositiveNumber(document.RootElement, "diameterMm");
            ValidatePositiveNumber(document.RootElement, "lengthM");
            ValidatePositiveNumber(document.RootElement, "kgPerMetre");
        }
        else if (category == "Cement")
            ValidatePositiveNumber(document.RootElement, "bagWeightKg");
        else if (category is "Sand" or "Aggregate")
            ValidatePositiveNumber(document.RootElement, "sizeMm");
        else if (category == "Other" &&
                 (!document.RootElement.TryGetProperty("specification", out var specification) ||
                  specification.ValueKind != JsonValueKind.String ||
                  string.IsNullOrWhiteSpace(specification.GetString())))
            throw new ValidationException("Other products require a specification.");
        return JsonSerializer.Serialize(document.RootElement, Json);
    }

    private static void ValidatePositiveNumber(JsonElement attributes, string propertyName)
    {
        if (attributes.TryGetProperty(propertyName, out var value) &&
            (value.ValueKind != JsonValueKind.Number || !value.TryGetDecimal(out var number) || number <= 0))
            throw new ValidationException($"{propertyName} must be a positive decimal.");
    }

    public static string NormalizeRegistration(string value)
    {
        var result = value.Trim().ToUpperInvariant().Replace(" ", "");
        if (!Regex.IsMatch(result, "^[A-Z0-9-]{4,20}$"))
            throw new ValidationException("Enter a valid vehicle registration number.");
        return result;
    }

    public static string NormalizeUnitCode(string value)
    {
        var code = value.Trim().ToUpperInvariant();
        if (!Regex.IsMatch(code, "^[A-Z][A-Z0-9._-]{0,15}$"))
            throw new ValidationException("Unit codes must start with a letter and contain up to 16 safe characters.");
        return code;
    }

    public static (string Gstin, string? Pan, string StateCode) ResolvePartyTaxIdentity(
        string? rawGstin, string? rawPan, string? rawStateCode)
    {
        var gstin = NormalizeGstin(rawGstin);
        if (string.IsNullOrEmpty(gstin))
            return (gstin, NormalizePan(rawPan), NormalizeState(rawStateCode));

        var gstinState = gstin[..2];
        var gstinPan = gstin.Substring(2, 10);
        var suppliedPan = NormalizePan(rawPan);
        if (suppliedPan is not null && suppliedPan != gstinPan)
            throw new ValidationException("The PAN does not match the PAN encoded in the GSTIN.");
        var suppliedState = string.IsNullOrWhiteSpace(rawStateCode)
            ? gstinState
            : NormalizeState(rawStateCode);
        if (suppliedState != gstinState)
            throw new ValidationException("The state code must match the GSTIN prefix.");
        return (gstin, gstinPan, gstinState);
    }

    public static (string Gstin, string StateCode) ResolveStateFromGstin(
        string? rawGstin, string? rawStateCode)
    {
        var gstin = NormalizeGstin(rawGstin);
        var stateCode = string.IsNullOrWhiteSpace(rawStateCode) && !string.IsNullOrEmpty(gstin)
            ? gstin[..2]
            : NormalizeState(rawStateCode);
        if (!string.IsNullOrEmpty(gstin) && gstin[..2] != stateCode)
            throw new ValidationException("The state code must match the GSTIN prefix.");
        return (gstin, stateCode);
    }

    public static string NormalizeState(string? value)
    {
        var state = value?.Trim() ?? "";
        if (!Regex.IsMatch(state, "^[0-9]{2}$"))
            throw new ValidationException("Use the two-digit GST state code.");
        return state;
    }

    public static string NormalizePartyTags(string? tagsJson)
    {
        if (string.IsNullOrWhiteSpace(tagsJson)) return "[]";
        string[]? tags;
        try
        {
            tags = JsonSerializer.Deserialize<string[]>(tagsJson);
        }
        catch (JsonException)
        {
            throw new ValidationException("Tags must be a JSON array of strings.");
        }
        if (tags is null || tags.Length > 50 ||
            tags.Any(tag => string.IsNullOrWhiteSpace(tag) || tag.Trim().Length > 40))
            throw new ValidationException("Use at most 50 non-empty tags of 40 characters or fewer.");
        return JsonSerializer.Serialize(tags.Select(tag => tag.Trim()).Distinct(StringComparer.OrdinalIgnoreCase));
    }

    public static string[] NormalizeRoles(string[] roles)
    {
        var allowed = new HashSet<string>(StringComparer.Ordinal)
            { "Customer", "Supplier", "Transporter", "Contractor", "ContactOnly", "PumpVendor" };
        var normalized = roles.Select(x => x.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Any(x => !allowed.Contains(x)))
            throw new ValidationException("Party roles must be Customer, Supplier, Transporter, Contractor, ContactOnly or PumpVendor.");
        return normalized;
    }

    public static void ValidateContactEmail(string? email)
    {
        if (Clean(email) is { } cleaned &&
            (!MailAddress.TryCreate(cleaned, out var address) || address.Address != cleaned))
            throw new ValidationException("Enter a valid contact email address.");
    }

    public static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static string? EmptyToNull(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    public static string Mask(string value) =>
        string.IsNullOrEmpty(value) ? "" : $"••••{value[^Math.Min(4, value.Length)..]}";
}
