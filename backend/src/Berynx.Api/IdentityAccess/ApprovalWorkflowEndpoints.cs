using Berynx.Application.IdentityAccess;
using Berynx.Application.IdentityAccess.Commands;
using Berynx.Application.IdentityAccess.Queries;

namespace Berynx.Api.IdentityAccess;

public static class ApprovalWorkflowEndpoints
{
    public static void MapApprovalWorkflowEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/approval-rules", async (GetApprovalRulesHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.Handle(new GetApprovalRulesQuery(), ct)));

        api.MapPost("/approval-rules", async (RuleWrite request,
            CreateApprovalRuleHandler handler, CancellationToken ct) =>
        {
            var result = await handler.Handle(new CreateApprovalRuleCommand(request), ct);
            return Results.Created($"/api/v1/m02/approval-rules/{result.RuleId}", result);
        });

        api.MapPut("/approval-rules/{id:guid}", async (Guid id, RuleWrite request,
            UpdateApprovalRuleHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.Handle(new UpdateApprovalRuleCommand(id, request), ct)));

        api.MapDelete("/approval-rules/{id:guid}", async (Guid id, long version,
            DeleteApprovalRuleHandler handler, CancellationToken ct) =>
        {
            await handler.Handle(new DeleteApprovalRuleCommand(id, version), ct);
            return Results.NoContent();
        });

        api.MapGet("/approvals/inbox", async (GetApprovalInboxHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.Handle(new GetApprovalInboxQuery(), ct)));

        api.MapGet("/approvals/{id:guid}/request", async (Guid id, GetApprovalInboxHandler handler, CancellationToken ct) =>
            await handler.Handle(new GetOwnApprovalQuery(id), ct) is { } request ? Results.Ok(request) : Results.NotFound());

        api.MapGet("/notifications", async (GetNotificationsHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.Handle(new GetNotificationsQuery(), ct)));

        api.MapPost("/notifications/{id:guid}/read", async (Guid id,
            MarkNotificationReadHandler handler, CancellationToken ct) =>
        {
            await handler.Handle(new MarkNotificationReadCommand(id), ct);
            return Results.NoContent();
        });

        api.MapPost("/approvals/{id:guid}/decision", async (Guid id, ApprovalDecisionRequest request,
            DecideApprovalHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.Handle(new DecideApprovalCommand(id, request), ct)));
    }
}
