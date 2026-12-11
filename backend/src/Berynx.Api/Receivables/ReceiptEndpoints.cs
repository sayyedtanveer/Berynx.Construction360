using Berynx.Api.Common;
using Berynx.Application.Receivables;
using Berynx.Application.Receivables.Commands.CancelReceipt;
using Berynx.Application.Receivables.Commands.ChequeAction;
using Berynx.Application.Receivables.Commands.CreateReceiptDraft;
using Berynx.Application.Receivables.Commands.PostReceipt;
using Berynx.Application.Receivables.Commands.ReconcileReceipt;
using Berynx.Application.Receivables.Commands.RefundAdvance;
using Berynx.Application.Receivables.Commands.WriteOff;
using Berynx.Application.Receivables.Queries;

namespace Berynx.Api.Receivables;

public static class ReceiptEndpoints
{
    public static RouteGroupBuilder MapReceiptRoutes(this RouteGroupBuilder api)
    {
        api.MapGet("/receipt-options", async (
            GetReceiptOptionsHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetReceiptOptionsQuery(), ct)).ToHttpResult());

        api.MapGet("/receipts/unreconciled", async (
            Guid? branchId, DateOnly? from, DateOnly? to,
            GetUnreconciledReceiptsHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetUnreconciledReceiptsQuery(branchId, from, to), ct)).ToHttpResult());

        api.MapGet("/customers/{customerId:guid}/open-invoices", async (
            Guid customerId, Guid? branchId, GetOpenInvoicesHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetOpenInvoicesQuery(customerId, branchId), ct)).ToHttpResult());

        api.MapGet("/customers/{customerId:guid}/statement", async (
            Guid customerId, Guid? branchId, DateOnly? from, DateOnly? to,
            GetCustomerStatementHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetCustomerStatementQuery(customerId, branchId, from, to), ct)).ToHttpResult());

        api.MapGet("/customer-statement-options", async (GetCustomerStatementHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetCustomerStatementOptionsQuery(), ct)).ToHttpResult());

        api.MapPost("/receipts/drafts", async (
            M11ReceiptDraftRequest request, CreateReceiptDraftHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CreateReceiptDraftCommand(request), ct)).ToHttpResult());

        api.MapGet("/receipts", async (
            Guid? customerId, string? status, ListReceiptsHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ListReceiptsQuery(customerId, status), ct)).ToHttpResult());

        api.MapGet("/receipts/{receiptId:guid}", async (
            Guid receiptId, GetReceiptRecordHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetReceiptRecordQuery(receiptId), ct)).ToHttpResult());

        api.MapPost("/receipts/{receiptId:guid}/post", async (
            Guid receiptId, M11ReceiptPostRequest request, PostReceiptHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new PostReceiptCommand(receiptId, request), ct)).ToHttpResult());

        api.MapPost("/receipts/{receiptId:guid}/cancel", async (
            Guid receiptId, M11ReceiptCancelRequest request, CancelReceiptHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CancelReceiptCommand(receiptId, request), ct)).ToHttpResult());

        api.MapPost("/receipts/{receiptId:guid}/cheque-action", async (
            Guid receiptId, M11ChequeActionRequest request, ChequeActionHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ChequeActionCommand(receiptId, request), ct)).ToHttpResult());

        api.MapPost("/receipts/{receiptId:guid}/refund-advance", async (
            Guid receiptId, M11AdvanceRefundRequest request, RefundAdvanceHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new RefundAdvanceCommand(receiptId, request), ct)).ToHttpResult());

        api.MapPost("/receipts/{receiptId:guid}/reconcile", async (
            Guid receiptId, M11ReconcileReceiptRequest request, ReconcileReceiptHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ReconcileReceiptCommand(receiptId, request), ct)).ToHttpResult());

        api.MapPost("/receipts/{receiptId:guid}/write-off", async (
            Guid receiptId, M11WriteOffRequest request, WriteOffReceiptHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new WriteOffReceiptCommand(receiptId, request), ct)).ToHttpResult());

        return api;
    }
}
