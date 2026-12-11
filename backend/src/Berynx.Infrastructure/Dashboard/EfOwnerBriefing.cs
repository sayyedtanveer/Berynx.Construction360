using System.Data;
using System.Text.Json;
using Berynx.Application.IdentityAccess;
using Berynx.Application.Tenancy;
using Berynx.Domain.Delivery;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Invoicing;
using Berynx.Infrastructure.Persistence;
using Berynx.Infrastructure.Procurement;
using Berynx.Infrastructure.Receivables;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Dashboard;

public sealed class EfOwnerBriefing(BerynxDbContext db, ITenantModuleAccess access, IIdentityAccessReadStore identity)
{
    private const int MaxRows = 20;

    public async Task<object> Read(Guid? branchId, CancellationToken ct)
    {
        await access.Require("M15", "m15.dashboard.view", ct);
        var user = await access.CurrentUser(ct);
        var dashboard = await access.Scopes(user.UserId, "m15.dashboard.view", ct);
        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var billing = await Scope("M10", "m10.invoices.view");
        var credit = await Scope("M06", "m06.orders.view");
        var dispatch = await Scope("M08", "m08.dispatch.view");
        var challans = await Scope("M09", "m09.challans.view");
        var receipt = await Scope("M11", "m11.receipts.view");
        var approval = await Scope("M02", "approvals.view");
        var costs = await Scope("M06", "global.view_cost");

        var tiles = new List<Tile>();
        var receivableBranches = WholeBranches(WholeBranches(dashboard, receipt, branchId), billing, branchId);
        if (receivableBranches.Count > 0)
        {
            var overdue = ReceivableAgeingQuery.Build(db, today, null, branchId, receivableBranches, onlyPastDue: true);
            var count = await overdue.CountAsync(ct);
            var rows = await overdue.Take(MaxRows).ToArrayAsync(ct);
            tiles.Add(new("Overdue receivables", "Available", count, rows
                .Select(x => new Item { Id = x.InvoiceId, RecordId = x.InvoiceId,
                    Label = x.Number, Status = "Overdue", Path = "/m10/invoices" }).ToArray()));
        }
        else tiles.Add(Unavailable("Overdue receivables"));

        var orderBranches = WholeBranches(dashboard, credit, branchId);
        var activeOrders = db.Set<M06SalesOrder>().Where(x => x.OrderDate <= today &&
            (x.Status == "Draft" || x.Status == "Pending approval" || x.Status == "Confirmed" || x.Status == "In fulfilment"));
        var orderIds = orderBranches.Where(x => x.ScopeId.HasValue).Select(x => x.ScopeId!.Value).ToArray();
        if (!orderBranches.Any(x => x.ScopeType == "All"))
            activeOrders = activeOrders.Where(x => x.BranchId.HasValue && orderIds.Contains(x.BranchId.Value));
        if (branchId is { } orderBranch) activeOrders = activeOrders.Where(x => x.BranchId == orderBranch);
        tiles.Add(orderBranches.Count == 0 ? Unavailable("Credit-risk orders") :
            await TileFrom("Credit-risk orders", activeOrders
                .Where(x => x.CreditStatus == "Blocked" || x.CreditStatus == "ApprovalRequired")
                .Select(x => new Item { Id = x.SalesOrderId, RecordId = x.SalesOrderId,
                    Label = x.Number, Status = x.CreditStatus, Path = "/m06/orders" }), ct));
        var costBranches = WholeBranches(orderBranches, costs, branchId);
        if (costBranches.Count == 0)
            tiles.Add(Unavailable("Loss-risk orders"));
        else
        {
            var costIds = costBranches.Where(x => x.ScopeId.HasValue).Select(x => x.ScopeId!.Value).ToArray();
            var eligibleOrders = costBranches.Any(x => x.ScopeType == "All") ? activeOrders :
                activeOrders.Where(x => x.BranchId.HasValue && costIds.Contains(x.BranchId.Value));
            var baseline = await eligibleOrders.Where(x => x.ConfirmedAt != null)
                .Select(x => new { x.SalesOrderId, x.Number, x.ConfirmedPurchaseCostsJson }).ToListAsync(ct);
            var rows = baseline.Select(x => new
            {
                x.SalesOrderId, x.Number,
                Costs = x.ConfirmedPurchaseCostsJson is { } data
                    ? JsonSerializer.Deserialize<ConfirmedPurchaseCosts>(data, PurchaseCostEvidence.Json) : null
            }).ToArray();
            var risk = rows.Where(x => x.Costs?.EstimatedMaterialCost > x.Costs?.SalesNetOfGst).ToArray();
            tiles.Add(new("Loss-risk orders", risk.Length == 0 ? "Awaiting full contribution coverage" :
                "Estimated material cost above confirmed sales", risk.Length == 0 ? null : risk.Length,
                risk.OrderBy(x => x.Number).ThenBy(x => x.SalesOrderId).Take(MaxRows).Select(x => new Item
                {
                    Id = x.SalesOrderId, RecordId = x.SalesOrderId, Label = x.Number,
                    Status = "Estimated material cost above confirmed sales", Path = "/m06/orders"
                }).ToArray()));
        }

        var dispatchBranches = WholeBranches(dashboard, dispatch, branchId);
        var dispatchIds = dispatchBranches.Where(x => x.ScopeId.HasValue).Select(x => x.ScopeId!.Value).ToArray();
        var trips = db.Set<M08Trip>().Where(x => x.Status == "Completed" && x.EvidenceState != "Verified");
        if (!dispatchBranches.Any(x => x.ScopeType == "All")) trips = trips.Where(x => dispatchIds.Contains(x.BranchId));
        if (branchId is { } tripBranch) trips = trips.Where(x => x.BranchId == tripBranch);
        tiles.Add(dispatchBranches.Count == 0 ? Unavailable("Unverified deliveries") :
            await TileFrom("Unverified deliveries", trips.Select(x =>
                new Item { Id = x.TripId, RecordId = x.PourId, Label = x.Number,
                    Status = x.EvidenceState, Path = "/m08/dispatch" }), ct));

        var challanBranches = WholeBranches(dashboard, challans, branchId);
        var challanIds = challanBranches.Where(x => x.ScopeId.HasValue).Select(x => x.ScopeId!.Value).ToArray();
        var eligible = BillableChallansQuery.Eligible(db).Where(x => x.ChallanDate <= today);
        if (!challanBranches.Any(x => x.ScopeType == "All")) eligible = eligible.Where(x => challanIds.Contains(x.BranchId));
        if (branchId is { } challanBranch) eligible = eligible.Where(x => x.BranchId == challanBranch);
        tiles.Add(challanBranches.Count == 0 ? Unavailable("Unbilled challans") :
            await TileFrom("Unbilled challans", eligible.Select(x =>
                new Item { Id = x.ChallanId, RecordId = x.ChallanId,
                    Label = x.Number, Status = x.Status, Path = "/m09/challans" }), ct));

        var approvalBranches = WholeBranches(dashboard, approval, branchId);
        if (approvalBranches.Count > 0)
        {
            var pending = (await identity.GetApprovalInbox(user, ct)).Where(x => x.Status == "Pending" &&
                (branchId is null || x.BranchId == branchId) &&
                (approvalBranches.Any(s => s.ScopeType == "All") || approvalBranches.Any(s => s.ScopeId == x.BranchId)))
                .ToArray();
            tiles.Add(new("Pending approvals", "Available", pending.Length,
                pending.Take(MaxRows).Select(x =>
                    new Item { Id = x.RequestId, RecordId = x.RequestId, Label = x.SourceType,
                        Status = x.Status, Path = "/m02/approvals" }).ToArray()));
        }
        else tiles.Add(Unavailable("Pending approvals"));
        return new { date = today, timeZone = "Asia/Kolkata", branchId, tiles };

        async Task<IReadOnlyList<(string ScopeType, Guid? ScopeId)>> Scope(string module, string permission)
        {
            try { await access.RequireModule(module, cancellationToken: ct); }
            catch (UnauthorizedAccessException) { return []; }
            return await access.Scopes(user.UserId, permission, ct);
        }
    }

    private static IReadOnlyList<(string ScopeType, Guid? ScopeId)> WholeBranches(
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> dashboard,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> source, Guid? selected)
    {
        var dashboardAll = dashboard.Any(x => x.ScopeType == "All");
        var sourceAll = source.Any(x => x.ScopeType == "All");
        if (selected is null && dashboardAll && sourceAll) return [("All", null)];
        var candidates = selected is { } branch ? new[] { branch } : dashboard.Concat(source)
            .Where(x => x.ScopeType == "Branch" && x.ScopeId.HasValue).Select(x => x.ScopeId!.Value).Distinct();
        return candidates.Where(id => (dashboardAll || dashboard.Contains(("Branch", id))) &&
            (sourceAll || source.Contains(("Branch", id)))).Select(id => ("Branch", (Guid?)id)).ToArray();
    }

    private static Tile Unavailable(string name) => new(name, "Unavailable in this scope", null, []);
    private static async Task<Tile> TileFrom(string name, IQueryable<Item> source, CancellationToken ct) =>
        new(name, "Available", await source.CountAsync(ct), await source.OrderBy(x => x.Label)
            .ThenBy(x => x.Id).Take(MaxRows).ToListAsync(ct));

    public sealed class Item
    {
        public Guid Id { get; init; }
        public Guid RecordId { get; init; }
        public string Label { get; init; } = "";
        public string Status { get; init; } = "";
        public string Path { get; init; } = "";
    }
    public sealed record Tile(string Title, string State, int? Count, IReadOnlyList<Item> Records);
}
