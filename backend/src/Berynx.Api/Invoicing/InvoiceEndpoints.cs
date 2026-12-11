using Berynx.Api.Common;
using Berynx.Application.Invoicing;
using Berynx.Application.Invoicing.Commands.BulkInvoiceRun;
using Berynx.Application.Invoicing.Commands.CancelInvoiceDraft;
using Berynx.Application.Invoicing.Commands.CancelPostedInvoice;
using Berynx.Application.Invoicing.Commands.CreateInvoiceDraft;
using Berynx.Application.Invoicing.Commands.PostInvoice;
using Berynx.Application.Invoicing.Queries.GetBulkInvoiceCandidates;
using Berynx.Application.Invoicing.Queries.GetEligibleChallans;
using Berynx.Application.Invoicing.Queries.GetInvoiceById;
using Berynx.Application.Invoicing.Queries.GetProformaPreview;
using Berynx.Application.Invoicing.Queries.ListInvoices;

namespace Berynx.Api.Invoicing;

public static class InvoiceEndpoints
{
    public static RouteGroupBuilder MapInvoiceRoutes(this RouteGroupBuilder api)
    {
        api.MapGet("/eligible-challans", async (
            Guid? branchId, GetEligibleChallansHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetEligibleChallansQuery(branchId), ct)).ToHttpResult());

        api.MapPost("/invoices/proforma-preview", async (
            M10ProformaPreviewParams request,
            GetProformaPreviewHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetProformaPreviewQuery(request.ChallanIds, request.BranchId), ct)).ToHttpResult());

        api.MapGet("/invoices/bulk-candidates", async (
            Guid branchId, DateOnly invoiceDate,
            GetBulkInvoiceCandidatesHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetBulkInvoiceCandidatesQuery(branchId, invoiceDate), ct)).ToHttpResult());

        api.MapPost("/invoices/bulk-run", async (
            M10BulkInvoiceRunRequest request,
            BulkInvoiceRunHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new BulkInvoiceRunCommand(request), ct)).ToHttpResult());

        api.MapGet("/invoices", async (
            string? status, Guid? branchId, int? page, int? pageSize,
            ListInvoicesHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ListInvoicesQuery(status, branchId, page, pageSize), ct)).ToHttpResult());

        api.MapPost("/invoices/drafts", async (
            M10CreateDraftRequest request, CreateInvoiceDraftHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CreateInvoiceDraftCommand(request), ct)).ToHttpResult());

        api.MapGet("/invoices/{invoiceId:guid}", async (
            Guid invoiceId, GetInvoiceByIdHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetInvoiceByIdQuery(invoiceId), ct)).ToHttpResult());

        api.MapPost("/invoices/{invoiceId:guid}/cancel-draft", async (
            Guid invoiceId, M10InvoiceActionRequest request,
            CancelInvoiceDraftHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CancelInvoiceDraftCommand(invoiceId, request), ct)).ToHttpResult());

        api.MapPost("/invoices/{invoiceId:guid}/post", async (
            Guid invoiceId, M10InvoiceActionRequest request,
            PostInvoiceHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new PostInvoiceCommand(invoiceId, request), ct)).ToHttpResult());

        api.MapPost("/invoices/{invoiceId:guid}/cancel", async (
            Guid invoiceId, M10InvoiceActionRequest request,
            CancelPostedInvoiceHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CancelPostedInvoiceCommand(invoiceId, request), ct)).ToHttpResult());

        return api;
    }
}
