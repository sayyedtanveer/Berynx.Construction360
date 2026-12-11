using Berynx.Api.Common;
using Berynx.Application.Quotations;
using Berynx.Application.Quotations.Commands;
using Berynx.Application.Quotations.Queries;

namespace Berynx.Api.Quotations;

public static class PublicQuotationEndpoints
{
    public static void MapPublicQuotationEndpoints(this RouteGroupBuilder publicApi)
    {
        publicApi.MapGet("/{token}", async (string token,
            QuotationQueryHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new GetPublicQuotationQuery(token), ct)).ToHttpResult());

        publicApi.MapPost("/{token}/otp", async (string token, PublicOtpRequest request,
            QuotationCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new SendPublicQuotationOtpCommand(token, request), ct)).ToHttpResult());

        publicApi.MapPost("/{token}/decision", async (string token, PublicDecisionRequest request,
            QuotationCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new RecordPublicQuotationDecisionCommand(token, request), ct)).ToHttpResult());
    }
}
