using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Receivables.Commands.Promises;

public sealed record CreatePromiseCommand(M11PromiseWrite Request);

public sealed class CreatePromiseHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IReceivablesWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(CreatePromiseCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.collections.manage", ct);
        var scopes = await access.Scopes(actor.UserId, "m11.collections.manage", ct);
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == command.Request.BranchId))
            return ApplicationResult.Forbid();
        if (command.Request.Amount <= 0 || command.Request.PromiseDate < DateOnly.FromDateTime(DateTime.UtcNow))
            throw new ValidationException("Promise date and amount must be valid.");
        return await store.CreatePromiseAsync(actor.UserId, tenant.TenantId, command.Request, scopes, ct);
    }
}
