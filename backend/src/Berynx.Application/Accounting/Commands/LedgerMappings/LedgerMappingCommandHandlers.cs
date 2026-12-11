using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;
using Berynx.Domain.Accounting;

namespace Berynx.Application.Accounting.Commands.LedgerMappings;

public sealed record CreateLedgerMappingCommand(M12LedgerMappingCreateRequest Request);
public sealed record DeactivateLedgerMappingCommand(Guid MappingId, M12LedgerMappingDeactivateRequest Request);

public sealed class CreateLedgerMappingHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IAccountingWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(CreateLedgerMappingCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.mappings.manage", ct);
        var code = command.Request.MappingCode?.Trim() ?? "";
        var ledgerCode = command.Request.LedgerCode?.Trim().ToLowerInvariant() ?? "";
        try { M12LedgerMappingRules.RequireValidRange(code, command.Request.EffectiveFrom, command.Request.EffectiveTo); }
        catch (InvalidOperationException ex) { throw new ValidationException(ex.Message); }
        if (command.Request.BranchId == Guid.Empty || string.IsNullOrWhiteSpace(ledgerCode))
            throw new ValidationException("Choose a mapping, branch and active account.");
        var scopes = await access.Scopes(actor.UserId, "m12.mappings.manage", ct);
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == command.Request.BranchId))
            return ApplicationResult.Forbid();
        return await store.CreateLedgerMappingAsync(
            actor.UserId, tenant.TenantId,
            command.Request with { MappingCode = code, LedgerCode = ledgerCode }, ct);
    }
}

public sealed class DeactivateLedgerMappingHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IAccountingWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(DeactivateLedgerMappingCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.mappings.manage", ct);
        if (string.IsNullOrWhiteSpace(command.Request.Reason))
            throw new ValidationException("A reason is required to deactivate a mapping.");
        var scopes = await access.Scopes(actor.UserId, "m12.mappings.manage", ct);
        return await store.DeactivateLedgerMappingAsync(actor.UserId, tenant.TenantId, command.MappingId, command.Request, scopes, ct);
    }
}
