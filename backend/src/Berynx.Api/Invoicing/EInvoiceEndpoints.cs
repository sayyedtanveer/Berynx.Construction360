using Berynx.Api.Common;
using Berynx.Application.Invoicing;
using Berynx.Application.Invoicing.Commands.CancelIrn;
using Berynx.Application.Invoicing.Commands.RecordEInvoice;

namespace Berynx.Api.Invoicing;

public static class EInvoiceEndpoints
{
    public static RouteGroupBuilder MapEInvoiceRoutes(this RouteGroupBuilder api)
    {
        api.MapPost("/invoices/{invoiceId:guid}/einvoice", async (
            Guid invoiceId, M10RecordEInvoiceRequest request,
            RecordEInvoiceHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new RecordEInvoiceCommand(invoiceId, request), ct)).ToHttpResult());

        api.MapPost("/invoices/{invoiceId:guid}/einvoice/cancel", async (
            Guid invoiceId, M10CancelIrnRequest request,
            CancelIrnHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CancelIrnCommand(invoiceId, request), ct)).ToHttpResult());

        return api;
    }
}
