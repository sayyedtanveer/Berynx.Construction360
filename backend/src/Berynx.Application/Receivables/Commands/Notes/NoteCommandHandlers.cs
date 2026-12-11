using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Receivables.Commands.Notes;

public sealed record CreateNoteDraftCommand(M11NoteDraftRequest Request);
public sealed record PostNoteCommand(Guid NoteId, M11NoteActionRequest Request);
public sealed record CancelNoteCommand(Guid NoteId, M11NoteActionRequest Request);

public sealed class CreateNoteDraftHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IReceivablesWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(CreateNoteDraftCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.create", ct);
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.create", ct);
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == command.Request.BranchId))
            return ApplicationResult.Forbid();
        if (string.IsNullOrWhiteSpace(command.Request.IdempotencyKey) || command.Request.IdempotencyKey.Length > 100)
            throw new ValidationException("An idempotency key of 1–100 characters is required.");
        return await store.CreateNoteDraftAsync(actor.UserId, tenant.TenantId, command.Request, scopes, ct);
    }
}

public sealed class PostNoteHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IReceivablesWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(PostNoteCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.post", ct);
        if (string.IsNullOrWhiteSpace(command.Request.Reason))
            throw new ValidationException("A posting confirmation reason is required.");
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.post", ct);
        return await store.PostNoteAsync(actor.UserId, tenant.TenantId, command.NoteId, command.Request, scopes, ct);
    }
}

public sealed class CancelNoteHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IReceivablesWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(CancelNoteCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.post", ct);
        if (string.IsNullOrWhiteSpace(command.Request.Reason) || command.Request.Reason.Trim().Length > 1000)
            throw new ValidationException("A cancellation reason of 1–1000 characters is required.");
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.post", ct);
        return await store.CancelNoteAsync(actor.UserId, tenant.TenantId, command.NoteId, command.Request, scopes, ct);
    }
}
