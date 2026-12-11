using Berynx.Api.Common;
using Berynx.Application.Masters;
using Berynx.Application.Masters.Commands;
using Berynx.Application.Masters.Queries;

namespace Berynx.Api.Masters;

public static class CommercialImportEndpoints
{
    public static void MapCommercialImportEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/units", async (bool includeInactive,
            FleetCommercialQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListUnitsQuery(includeInactive), ct)));

        api.MapPost("/units", async (UnitWrite request,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateUnitCommand(request), ct)).ToHttpResult());

        api.MapPut("/units/{unitCode}", async (string unitCode, UnitWrite request,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new UpdateUnitCommand(unitCode, request), ct)));

        api.MapPost("/units/{unitCode}/deactivate", async (string unitCode, long version,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new DeactivateUnitCommand(unitCode, version), ct);
            return Results.NoContent();
        });

        api.MapGet("/unit-conversions", async (bool includeInactive,
            FleetCommercialQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListConversionsQuery(includeInactive), ct)));

        api.MapPost("/unit-conversions", async (ConversionWrite request,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateConversionCommand(request), ct)).ToHttpResult());

        api.MapPost("/unit-conversions/{conversionId:guid}/deactivate", async (Guid conversionId, long version,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new DeactivateConversionCommand(conversionId, version), ct);
            return Results.NoContent();
        });

        api.MapGet("/payment-terms", async (bool includeInactive,
            FleetCommercialQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListPaymentTermsQuery(includeInactive), ct)));

        api.MapPost("/payment-terms", async (PaymentTermWrite request,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new CreatePaymentTermCommand(request), ct)));

        api.MapPost("/payment-terms/{paymentTermId:guid}/deactivate", async (Guid paymentTermId, long version,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new DeactivatePaymentTermCommand(paymentTermId, version), ct);
            return Results.NoContent();
        });

        api.MapGet("/charge-types", async (bool includeInactive,
            FleetCommercialQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListChargeTypesQuery(includeInactive), ct)));

        api.MapPost("/charge-types", async (ChargeTypeWrite request,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new CreateChargeTypeCommand(request), ct)));

        api.MapPost("/charge-types/{chargeTypeId:guid}/deactivate", async (Guid chargeTypeId, long version,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new DeactivateChargeTypeCommand(chargeTypeId, version), ct);
            return Results.NoContent();
        });

        api.MapGet("/bank-cash-accounts", async (FleetCommercialQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListOnboardingAccountsQuery(), ct)));

        api.MapPut("/bank-cash-accounts", async (long version, OnboardingAccountWrite[] accounts,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new ReplaceOnboardingAccountsCommand(version, accounts), ct);
            return Results.NoContent();
        });

        api.MapGet("/imports/initial-workbook", (FleetCommercialQueryHandlers handlers) =>
        {
            var file = handlers.GetInitialSetupWorkbook();
            return Results.File(file.Content, file.ContentType, file.FileName);
        });

        api.MapGet("/imports/templates/{entityType}", (string entityType, string? format, FleetCommercialQueryHandlers handlers) =>
        {
            var file = handlers.Handle(new GetImportTemplateQuery(entityType, format));
            return Results.File(file.Content, file.ContentType, file.FileName);
        });

        api.MapGet("/imports/history/{entityType}", async (string entityType, FleetCommercialQueryHandlers handlers,
            CancellationToken ct) => Results.Ok(await handlers.Handle(new ListMasterImportHistoryQuery(entityType), ct)));

        api.MapGet("/imports/products/edit-workbook", async (string? q,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
        {
            var file = await handlers.Handle(new ExportProductEditsCommand(q), ct);
            return Results.File(file.Content, file.ContentType, file.FileName);
        });

        api.MapPost("/imports/{entityType}/preview", async (string entityType, IFormFile file,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
        {
            await using var stream = file.OpenReadStream();
            var upload = new ImportUploadFile(file.FileName, file.Length, stream);
            return Results.Ok(await handlers.Handle(new PreviewImportCommand(entityType, upload), ct));
        }).DisableAntiforgery();

        api.MapGet("/imports/payment-terms/edit-workbook", async (string? q,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
        {
            var file = await handlers.Handle(new ExportPaymentTermEditsCommand(q), ct);
            return Results.File(file.Content, file.ContentType, file.FileName);
        });

        api.MapPost("/imports/{batchId:guid}/confirm", async (Guid batchId, ConfirmImportWrite request,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ConfirmImportCommand(batchId, request), ct)));

        api.MapPost("/imports/{batchId:guid}/undo", async (Guid batchId,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new UndoImportCommand(batchId), ct)));
    }
}
