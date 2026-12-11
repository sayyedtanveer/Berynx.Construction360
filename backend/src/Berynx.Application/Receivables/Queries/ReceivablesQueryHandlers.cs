using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Receivables.Queries;

public sealed record GetReceiptOptionsQuery;
public sealed record GetOpenInvoicesQuery(Guid CustomerId, Guid? BranchId);
public sealed record GetCustomerStatementQuery(Guid CustomerId, Guid? BranchId, DateOnly? From, DateOnly? To);
public sealed record GetCustomerStatementOptionsQuery;
public sealed record ListReceiptsQuery(Guid? CustomerId, string? Status);
public sealed record ListNotesQuery(string? NoteType, Guid? CustomerId, string? Status);
public sealed record GetReceiptRecordQuery(Guid ReceiptId);
public sealed record GetNoteRecordQuery(Guid NoteId);
public sealed record GetUnreconciledReceiptsQuery(Guid? BranchId, DateOnly? From, DateOnly? To);

public sealed class GetReceiptOptionsHandler(ITenantModuleAccess access, IReceivablesReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetReceiptOptionsQuery _, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.create", ct);
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.create", ct);
        return ApplicationResult.Ok(await readStore.GetReceiptOptionsAsync(scopes, ct));
    }
}

public sealed class GetOpenInvoicesHandler(ITenantModuleAccess access, IReceivablesReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetOpenInvoicesQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.create", ct);
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.create", ct);
        return ApplicationResult.Ok(await readStore.GetOpenInvoicesAsync(query.CustomerId, query.BranchId, scopes, ct));
    }
}

public sealed class GetCustomerStatementHandler(ITenantModuleAccess access, IReceivablesReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetCustomerStatementOptionsQuery _, CancellationToken ct)
    {
        await access.Require("M11", "m11.receipts.view", ct);
        var actor = await access.CurrentUser(ct);
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.view", ct);
        return ApplicationResult.Ok(await readStore.GetStatementOptionsAsync(scopes, ct));
    }

    public async Task<ApplicationResult> HandleAsync(GetCustomerStatementQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.view", ct);
        if (query.From.HasValue && query.To.HasValue && query.From.Value > query.To.Value)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]>
            {
                ["from"] = ["The statement start date must be on or before the end date."]
            });
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.view", ct);
        var statement = await readStore.GetCustomerStatementAsync(query.CustomerId, query.BranchId, query.From, query.To, scopes, ct);
        return statement is null ? ApplicationResult.NotFound() : ApplicationResult.Ok(statement);
    }
}

public sealed class ListReceiptsHandler(ITenantModuleAccess access, IReceivablesReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(ListReceiptsQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.view", ct);
        return ApplicationResult.Ok(await readStore.ListReceiptsAsync(query.CustomerId, query.Status, scopes, ct));
    }
}

public sealed class ListNotesHandler(ITenantModuleAccess access, IReceivablesReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(ListNotesQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.view", ct);
        return ApplicationResult.Ok(await readStore.ListNotesAsync(query.NoteType, query.CustomerId, query.Status, scopes, ct));
    }
}

public sealed class GetReceiptRecordHandler(ITenantModuleAccess access, IReceivablesReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetReceiptRecordQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.view", ct);
        var receipt = await readStore.GetReceiptRecordAsync(query.ReceiptId, scopes, ct);
        return receipt is null ? ApplicationResult.NotFound() : ApplicationResult.Ok(receipt);
    }
}

public sealed class GetNoteRecordHandler(ITenantModuleAccess access, IReceivablesReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetNoteRecordQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.view", ct);
        var note = await readStore.GetNoteRecordAsync(query.NoteId, scopes, ct);
        return note is null ? ApplicationResult.NotFound() : ApplicationResult.Ok(note);
    }
}

public sealed class GetUnreconciledReceiptsHandler(ITenantModuleAccess access, IReceivablesReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetUnreconciledReceiptsQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.view", ct);
        return ApplicationResult.Ok(await readStore.GetUnreconciledReceiptsAsync(query.BranchId, query.From, query.To, scopes, ct));
    }
}
