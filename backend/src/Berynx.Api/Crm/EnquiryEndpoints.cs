using Berynx.Api.Common;
using Berynx.Application.Crm;
using Berynx.Application.Crm.Commands;
using Berynx.Application.Crm.Queries;

namespace Berynx.Api.Crm;

public static class EnquiryEndpoints
{
    public static void MapEnquiryEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/enquiries", async (
            string? q, string? status, Guid? ownerId, Guid? branchId, Guid? customerId,
            int page, int pageSize, CrmQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(
                new ListEnquiriesQuery(q, status, ownerId, branchId, customerId, page, pageSize), ct)));

        api.MapPost("/enquiries", async (EnquiryWrite request,
            CrmCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateEnquiryCommand(request), ct)).ToHttpResult());

        api.MapGet("/enquiries/{enquiryId:guid}", async (Guid enquiryId,
            CrmQueryHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new GetEnquiryDetailQuery(enquiryId), ct)).ToHttpResult());

        api.MapPut("/enquiries/{enquiryId:guid}", async (Guid enquiryId, EnquiryWrite request,
            CrmCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new UpdateEnquiryCommand(enquiryId, request), ct)).ToHttpResult());

        api.MapPost("/enquiries/{enquiryId:guid}/status", async (Guid enquiryId, StatusWrite request,
            CrmCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new ChangeEnquiryStatusCommand(enquiryId, request), ct)).ToHttpResult());

        api.MapPost("/enquiries/{enquiryId:guid}/assign", async (Guid enquiryId, AssignmentWrite request,
            CrmCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new AssignEnquiryCommand(enquiryId, request), ct)).ToHttpResult());

        api.MapPost("/enquiries/{enquiryId:guid}/activities", async (Guid enquiryId, ActivityWrite request,
            CrmCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new AddEnquiryActivityCommand(enquiryId, request), ct)).ToHttpResult());

        api.MapGet("/enquiries/{enquiryId:guid}/assignment-history", async (Guid enquiryId,
            CrmQueryHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new GetAssignmentHistoryQuery(enquiryId), ct)).ToHttpResult());

        api.MapGet("/follow-ups", async (string? bucket, CrmQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListFollowUpsQuery(bucket), ct)));

        api.MapPost("/follow-ups/{followUpId:guid}/complete", async (Guid followUpId, FollowUpWrite request,
            CrmCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CompleteFollowUpCommand(followUpId, request), ct)).ToHttpResult());

        api.MapGet("/analytics", async (DateOnly? from, DateOnly? to, Guid? ownerId,
            CrmQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new GetCrmAnalyticsQuery(from, to, ownerId), ct)));

        api.MapPost("/enquiries/{enquiryId:guid}/reopen", async (Guid enquiryId, StatusWrite request,
            CrmCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new ReopenLostEnquiryCommand(enquiryId, request), ct)).ToHttpResult());
    }
}
