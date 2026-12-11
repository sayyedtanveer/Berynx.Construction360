using Berynx.Api.Common;
using Berynx.Application.Masters;
using Berynx.Application.Masters.Commands;
using Berynx.Application.Masters.Queries;

namespace Berynx.Api.Masters;

public static class PartyEndpoints
{
    public static void MapPartyEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/parties", async (string? role, string? search,
            PartyCustomerQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListPartiesQuery(role, search), ct)));

        api.MapGet("/capabilities", async (PartyCustomerQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new GetMasterCapabilitiesQuery(), ct)));

        api.MapPost("/parties", async (PartyWrite request,
            PartyCustomerCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreatePartyCommand(request), ct)).ToHttpResult());

        api.MapGet("/parties/duplicates", async (string mobile,
            PartyCustomerQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new FindPartyMobileDuplicatesQuery(mobile), ct)));

        api.MapPut("/parties/{partyId:guid}", async (Guid partyId, PartyWrite request,
            PartyCustomerCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new UpdatePartyCommand(partyId, request), ct)));

        api.MapPost("/parties/{partyId:guid}/deactivate", async (Guid partyId, long version,
            PartyCustomerCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new DeactivatePartyCommand(partyId, version), ct);
            return Results.NoContent();
        });

        api.MapPost("/parties/{partyId:guid}/merge", async (Guid partyId, MergePartyWrite request,
            PartyCustomerCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new MergePartyCommand(partyId, request), ct)));

        api.MapGet("/parties/{partyId:guid}/duplicates", async (Guid partyId,
            PartyCustomerQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new FindPartyDuplicatesQuery(partyId), ct)));

        api.MapGet("/customers/{partyId:guid}/360", async (Guid partyId,
            PartyCustomerQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new GetCustomer360Query(partyId), ct)));

        api.MapGet("/customers/{partyId:guid}/credit-evaluation", async (Guid partyId, decimal? amount,
            PartyCustomerQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new EvaluateCreditQuery(partyId, amount), ct)));

        api.MapPost("/customers/{partyId:guid}/credit-override", async (Guid partyId, CreditOverrideWrite request,
            PartyCustomerCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new RequestCreditOverrideCommand(partyId, request), ct)).ToHttpResult());

        api.MapGet("/parties/{partyId:guid}/bank-accounts", async (Guid partyId,
            PartyCustomerQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListPartyBankAccountsQuery(partyId), ct)));

        api.MapGet("/parties/{partyId:guid}/bank-accounts/audit", async (Guid partyId,
            PartyCustomerQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new GetPartyBankAccountAuditQuery(partyId), ct)));

        api.MapPost("/party-bank-accounts", async (PartyBankAccountWrite request,
            PartyCustomerCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreatePartyBankAccountCommand(request), ct)).ToHttpResult());

        api.MapPut("/party-bank-accounts/{bankAccountId:guid}", async (Guid bankAccountId,
            PartyBankAccountUpdate request, PartyCustomerCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new UpdatePartyBankAccountCommand(bankAccountId, request), ct)));

        api.MapPost("/party-bank-accounts/{bankAccountId:guid}/deactivate", async (Guid bankAccountId, long version,
            PartyCustomerCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new DeactivatePartyBankAccountCommand(bankAccountId, version), ct);
            return Results.NoContent();
        });
    }
}
