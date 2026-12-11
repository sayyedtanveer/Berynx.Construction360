using System.Globalization;
using System.Text;
using Berynx.Domain.IdentityAccess;

namespace Berynx.Application.IdentityAccess.Queries;

public sealed record GetDelegationsQuery;
public sealed record GetAuditEventsQuery(Guid? UserId, string? Entity, string? Action, DateTimeOffset? From, DateTimeOffset? To);
public sealed record ExportAuditEventsQuery(Guid? UserId, string? Entity, string? Action, DateTimeOffset? From, DateTimeOffset? To);

public sealed class GetDelegationsHandler(IM02Access access, IIdentityAccessReadStore readStore)
{
    public async Task<IReadOnlyList<M02Delegation>> Handle(GetDelegationsQuery query, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        return await readStore.GetDelegations(current.UserId, ct);
    }
}

public sealed class GetAuditEventsHandler(IM02Access access, IIdentityAccessReadStore readStore)
{
    public async Task<IReadOnlyList<M02AuditEvent>> Handle(GetAuditEventsQuery query, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "audit.view", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        var canViewCost = await access.CanAccess(current.UserId, "global.view_cost", null, null, null, ct);
        return await readStore.GetAuditEvents(
            query.UserId, query.Entity, query.Action, query.From, query.To, canViewCost, 500, ct);
    }
}

public sealed class ExportAuditEventsHandler(IM02Access access, IIdentityAccessReadStore readStore)
{
    public async Task<byte[]> Handle(ExportAuditEventsQuery query, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "audit.export", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        var canViewCost = await access.CanAccess(current.UserId, "global.view_cost", null, null, null, ct);
        var events = await readStore.GetAuditEvents(
            query.UserId, query.Entity, query.Action, query.From, query.To, canViewCost, 10_000, ct);

        var csv = new StringBuilder("At,Actor,Action,EntityType,EntityId,Before,After,Reason,IpAddress,Device\r\n");
        foreach (var item in events)
        {
            csv.AppendLine(string.Join(',', new[]
            {
                item.At.ToString("O", CultureInfo.InvariantCulture), item.ActorSubject, item.Action,
                item.EntityType, item.EntityId?.ToString(), item.Before, item.After, item.Reason,
                item.IpAddress, item.Device
            }.Select(Csv)));
        }
        return Encoding.UTF8.GetBytes(csv.ToString());
    }

    private static string Csv(string? value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
}
