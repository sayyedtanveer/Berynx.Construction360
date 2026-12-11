using Berynx.Api.Common;
using Berynx.Application.Crm;
using Berynx.Application.Crm.Commands;
using Berynx.Application.Crm.Queries;

namespace Berynx.Api.Crm;

public static class AssignmentSlaEndpoints
{
    public static void MapAssignmentSlaEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/assignment-rules", async (CrmQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListAssignmentRulesQuery(), ct)));

        api.MapPost("/assignment-rules", async (AssignmentRuleWrite request,
            CrmCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateAssignmentRuleCommand(request), ct)).ToHttpResult());

        api.MapPut("/assignment-rules/{ruleId:guid}", async (Guid ruleId, AssignmentRuleWrite request,
            CrmCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new UpdateAssignmentRuleCommand(ruleId, request), ct)).ToHttpResult());

        api.MapPost("/reassign-inactive", async (BulkReassignment[] requests,
            CrmCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ReassignInactiveEnquiriesCommand(requests), ct)));

        api.MapPost("/sla/refresh", async (CrmCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new RefreshSlaNotificationsCommand(), ct)));
    }
}
