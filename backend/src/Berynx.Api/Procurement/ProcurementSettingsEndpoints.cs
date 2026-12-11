using Berynx.Api.Common;
using Berynx.Application.Procurement;
using Berynx.Application.Procurement.Commands.Settings;
using Berynx.Application.Procurement.Queries;

namespace Berynx.Api.Procurement;

public static class ProcurementSettingsEndpoints
{
    public static void MapProcurementSettingsEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/settings/receipt-tolerances", async (
            GetReceiptTolerancesHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetReceiptTolerancesQuery(), ct)).ToHttpResult());

        api.MapPut("/settings/receipt-tolerances", async (
            M07ReceiptToleranceWrite request, UpdateReceiptTolerancesHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new UpdateReceiptTolerancesCommand(request), ct)).ToHttpResult());
    }
}
