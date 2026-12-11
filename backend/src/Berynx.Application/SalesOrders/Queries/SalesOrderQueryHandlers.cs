using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.SalesOrders.Queries;

public sealed record GetDeliveryTolerancesQuery;
public sealed record ListSalesOrdersQuery(
    string? Q, string? Status, Guid? CustomerId, Guid? SiteId, Guid? ProductId,
    Guid? BranchId, DateOnly? From, DateOnly? To, int Page, int PageSize);
public sealed record GetSalesOrderByIdQuery(Guid OrderId);
public sealed record GetSalesOrderConfirmationQuery(Guid OrderId);
public sealed record GetPendingOrdersReportQuery(
    Guid? CustomerId, Guid? SiteId, Guid? ProductId, Guid? BranchId, string? Format);

public sealed class GetDeliveryTolerancesHandler(ITenantModuleAccess access, ISalesOrderReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetDeliveryTolerancesQuery _, CancellationToken ct)
    {
        await access.Require("M06", "m06.orders.view", ct);
        return ApplicationResult.Ok(await readStore.GetDeliveryTolerancesAsync(ct));
    }
}

public sealed class ListSalesOrdersHandler(ITenantModuleAccess access, ISalesOrderReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(ListSalesOrdersQuery query, CancellationToken ct)
    {
        var user = await access.CurrentUser(ct);
        await access.Require("M06", "m06.orders.view", ct);
        var scopes = await access.Scopes(user.UserId, "m06.orders.view", ct);
        return ApplicationResult.Ok(await readStore.ListOrdersAsync(
            user.UserId, query.Q, query.Status, query.CustomerId, query.SiteId, query.ProductId,
            query.BranchId, query.From, query.To, query.Page, query.PageSize, scopes, ct));
    }
}

public sealed class GetSalesOrderByIdHandler(ITenantModuleAccess access, ISalesOrderReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetSalesOrderByIdQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M06", "m06.orders.view", ct);
        var scopeCtx = await readStore.GetOrderScopeContextAsync(query.OrderId, ct);
        if (scopeCtx is null || !await InViewScope(access, actor.UserId, scopeCtx, ct))
            return ApplicationResult.NotFound();

        var canViewCost = await access.CanAccess("M06", actor.UserId, "global.view_cost",
            scopeCtx.BranchId, null, scopeCtx.SalesOwnerUserId, ct, write: false);
        var detail = await readStore.GetOrderDetailAsync(query.OrderId, canViewCost, ct);
        return detail is null ? ApplicationResult.NotFound() : ApplicationResult.Ok(detail);
    }

    internal static async Task<bool> InViewScope(
        ITenantModuleAccess access, Guid userId, SalesOrderScopeContext ctx, CancellationToken ct)
    {
        if (await access.CanAccess("M06", userId, "m06.orders.view", ctx.BranchId, null, ctx.SalesOwnerUserId, ct, write: false))
            return true;
        if (ctx.PreferredPlantIds.Length == 0) return false;
        var scopes = await access.Scopes(userId, "m06.orders.view", ct);
        var plants = scopes.Where(x => x.ScopeType == "Plant" && x.ScopeId != null)
            .Select(x => x.ScopeId!.Value).ToHashSet();
        return ctx.PreferredPlantIds.Any(plants.Contains);
    }
}

public sealed class GetSalesOrderConfirmationHandler(ITenantModuleAccess access, ISalesOrderReadStore readStore)
{
    public async Task<string?> HandleAsync(GetSalesOrderConfirmationQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M06", "m06.orders.view", ct);
        var scopeCtx = await readStore.GetOrderScopeContextAsync(query.OrderId, ct);
        if (scopeCtx is null) return null;

        var inScope = await access.CanAccess("M06", actor.UserId, "m06.orders.view",
            scopeCtx.BranchId, null, scopeCtx.SalesOwnerUserId, ct, write: false);
        if (!inScope && scopeCtx.PreferredPlantIds.Length > 0)
        {
            var scopes = await access.Scopes(actor.UserId, "m06.orders.view", ct);
            var plants = scopes.Where(x => x.ScopeType == "Plant" && x.ScopeId != null)
                .Select(x => x.ScopeId!.Value).ToHashSet();
            inScope = scopeCtx.PreferredPlantIds.Any(plants.Contains);
        }
        return inScope ? await readStore.GetConfirmationHtmlAsync(query.OrderId, ct) : null;
    }
}

public sealed class GetPendingOrdersReportHandler(ITenantModuleAccess access, ISalesOrderReadStore readStore)
{
    public async Task<PendingOrdersReportOutput> HandleAsync(GetPendingOrdersReportQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        var export = string.Equals(query.Format, "csv", StringComparison.OrdinalIgnoreCase);
        var permission = export ? "m06.orders.export" : "m06.orders.report";
        await access.Require("M06", permission, ct);
        var scopes = await access.Scopes(actor.UserId, permission, ct);
        var canViewCost = await access.CanAccess("M06", actor.UserId, "global.view_cost",
            null, null, null, ct, write: false);
        return await readStore.GetPendingOrdersReportAsync(
            actor.UserId, query.CustomerId, query.SiteId, query.ProductId, query.BranchId,
            export, canViewCost, scopes, ct);
    }
}
