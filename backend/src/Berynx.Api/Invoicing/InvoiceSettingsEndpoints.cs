using Berynx.Api.Common;
using Berynx.Application.Invoicing;
using Berynx.Application.Invoicing.Commands.UpdateInvoicingSettings;
using Berynx.Application.Invoicing.Queries.GetInvoicingSettings;

namespace Berynx.Api.Invoicing;

public static class InvoiceSettingsEndpoints
{
    public static RouteGroupBuilder MapInvoiceSettingsRoutes(this RouteGroupBuilder api)
    {
        api.MapGet("/settings", async (
            GetInvoicingSettingsHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetInvoicingSettingsQuery(), ct)).ToHttpResult());

        api.MapPut("/settings", async (
            M10UpdateSettingsRequest request, UpdateInvoicingSettingsHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new UpdateInvoicingSettingsCommand(request), ct)).ToHttpResult());

        return api;
    }
}
