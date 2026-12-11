using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Accounting.Commands.Accounts;

public sealed record CreateAccountCommand(M12AccountWrite Request);
public sealed record RenameAccountCommand(string Code, M12AccountRename Request);
public sealed record DeactivateAccountCommand(string Code, M12AccountDeactivate Request);

public sealed class CreateAccountHandler(ITenantModuleAccess access, IAccountingWriteStore store)
{
    private static readonly string[] AccountGroups = ["Assets", "Liabilities", "Equity", "Income", "Expenses"];

    public async Task<ApplicationResult> HandleAsync(CreateAccountCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.accounts.manage", ct);
        var scopes = await access.Scopes(actor.UserId, "m12.accounts.manage", ct);
        if (!scopes.Any(x => x.ScopeType == "All")) return ApplicationResult.Forbid();

        var code = command.Request.Code?.Trim().ToLowerInvariant() ?? "";
        var name = command.Request.Name?.Trim() ?? "";
        var group = command.Request.Group?.Trim() ?? "";
        if (!Regex.IsMatch(code, "^[A-Za-z0-9][A-Za-z0-9_-]{1,63}$") || name.Length is < 2 or > 120 ||
            !AccountGroups.Contains(group, StringComparer.Ordinal))
            throw new ValidationException("Account code, name and group are invalid.");

        return await store.CreateAccountAsync(actor.UserId, command.Request with { Code = code, Name = name, Group = group }, ct);
    }
}

public sealed class RenameAccountHandler(ITenantModuleAccess access, IAccountingWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(RenameAccountCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.accounts.manage", ct);
        var scopes = await access.Scopes(actor.UserId, "m12.accounts.manage", ct);
        if (!scopes.Any(x => x.ScopeType == "All")) return ApplicationResult.Forbid();

        var name = command.Request.Name?.Trim() ?? "";
        if (name.Length is < 2 or > 120)
            throw new ValidationException("Account name must contain 2-120 characters.");

        return await store.RenameAccountAsync(actor.UserId, Uri.UnescapeDataString(command.Code), command.Request with { Name = name }, ct);
    }
}

public sealed class DeactivateAccountHandler(ITenantModuleAccess access, IAccountingWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(DeactivateAccountCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.accounts.manage", ct);
        var scopes = await access.Scopes(actor.UserId, "m12.accounts.manage", ct);
        if (!scopes.Any(x => x.ScopeType == "All")) return ApplicationResult.Forbid();

        if (string.IsNullOrWhiteSpace(command.Request.Reason))
            throw new ValidationException("A reason is required to deactivate an account.");

        return await store.DeactivateAccountAsync(actor.UserId, Uri.UnescapeDataString(command.Code), command.Request, ct);
    }
}
