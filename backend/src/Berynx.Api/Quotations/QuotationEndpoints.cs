using System.Text;
using Berynx.Api.Common;
using Berynx.Application.Common;
using Berynx.Application.Quotations;
using Berynx.Application.Quotations.Commands;
using Berynx.Application.Quotations.Queries;
using Berynx.Application.Tenancy;

namespace Berynx.Api.Quotations;

public static class QuotationEndpoints
{
    public static void MapQuotationEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/quotations", async (
            string? q, string? status, Guid? customerId, Guid? ownerId, Guid? branchId,
            int page, int pageSize, QuotationQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(
                new ListQuotationsQuery(q, status, customerId, ownerId, branchId, page, pageSize), ct)));

        api.MapGet("/quotations/{quotationId:guid}", async (Guid quotationId,
            QuotationQueryHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new GetQuotationDetailQuery(quotationId), ct)).ToHttpResult());

        api.MapPost("/quotations", async (QuoteWrite request,
            QuotationCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateQuotationCommand(request), ct)).ToHttpResult());

        api.MapPost("/quotations/from-enquiry/{enquiryId:guid}", async (Guid enquiryId,
            QuoteFromEnquiryWrite request, QuotationCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateQuotationFromEnquiryCommand(enquiryId, request), ct)).ToHttpResult());

        api.MapPut("/quotations/{quotationId:guid}", async (Guid quotationId, QuoteWrite request,
            QuotationCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new UpdateQuotationDraftCommand(quotationId, request), ct)).ToHttpResult());

        api.MapPost("/quotations/{quotationId:guid}/revise", async (Guid quotationId, QuoteWrite request,
            QuotationCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new ReviseQuotationCommand(quotationId, request), ct)).ToHttpResult());

        api.MapPost("/quotations/{quotationId:guid}/clone", async (Guid quotationId, QuoteWrite request,
            QuotationCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CloneQuotationCommand(quotationId, request), ct)).ToHttpResult());

        api.MapPost("/quotations/{quotationId:guid}/issue", async (Guid quotationId,
            QuotationCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new IssueQuotationCommand(quotationId), ct)).ToHttpResult());
        api.MapPost("/quotations/{quotationId:guid}/whatsapp-share", async (Guid quotationId,
            ITenantModuleAccess access, IQuotationsWriteStore store, CancellationToken ct) =>
        {
            await access.Require("M05", "m05.quotations.issue", ct);
            var actor = await access.CurrentUser(ct);
            return (await store.OpenWhatsAppShare(actor, quotationId, ct)).ToHttpResult();
        });

        api.MapPost("/quotations/{quotationId:guid}/cancel", async (Guid quotationId,
            QuotationCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CancelQuotationCommand(quotationId), ct)).ToHttpResult());

        api.MapGet("/quotations/{quotationId:guid}/print", async (Guid quotationId,
            QuotationQueryHandlers handlers, CancellationToken ct) =>
        {
            var result = await handlers.Handle(new GetQuotationPrintQuery(quotationId), ct);
            if (result.Kind == ApplicationResultKind.NotFound)
                return Results.NotFound();
            return Results.Content((string)result.Payload!, "text/html; charset=utf-8", Encoding.UTF8);
        });

        api.MapGet("/customers/{customerId:guid}/quotations", async (Guid customerId, int page, int pageSize,
            QuotationQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new GetCustomerQuotationsQuery(customerId, page, pageSize), ct)));
    }
}
