using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace Berynx.Domain.IdentityAccess.Policies;

public static class PermissionScopePolicy
{
    public static readonly string[] Actions =
        ["view", "create", "edit", "approve", "cancel", "export", "print", "view_cost"];

    public static void ValidatePermission(string permissionCode)
    {
        var parts = permissionCode.Split('.', StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || string.IsNullOrWhiteSpace(parts[0]) ||
            !Actions.Contains(parts[1], StringComparer.Ordinal))
            throw new ValidationException("Choose a permission from the server catalog.");
    }

    public static void ValidateScope(string scopeType, Guid? scopeId)
    {
        if (scopeType is not ("All" or "Branch" or "Plant" or "Own") ||
            (scopeType is "Branch" or "Plant") != scopeId.HasValue)
            throw new ValidationException("Choose All, Branch, Plant or Own scope with a matching scope ID.");
    }

    public static void ValidateInvitation(string? email, string? mobile, string[] roleKeys)
    {
        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(mobile))
            throw new ValidationException("Provide an email address or mobile number.");
        if (email is not null &&
            (!MailAddress.TryCreate(email, out var parsed) || parsed.Address != email))
            throw new ValidationException("Enter a valid email address.");
        if (mobile is not null && !Regex.IsMatch(mobile, @"^\+[1-9][0-9]{7,14}$"))
            throw new ValidationException("Enter a mobile number in international +country-code format.");
        if (roleKeys.Length == 0 || roleKeys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != roleKeys.Length)
            throw new ValidationException("Assign at least one distinct role.");
    }

    public static DateTimeOffset InvitationExpiry(DateTimeOffset sentAt) => sentAt.AddHours(72);
}
