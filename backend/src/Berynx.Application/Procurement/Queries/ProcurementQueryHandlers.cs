using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Procurement.Queries;

public sealed record ListPurchaseOrdersQuery(int Page, int PageSize, string? Status, Guid? SupplierPartyId, Guid? SalesOrderId);
public sealed record GetPurchaseOrderByIdQuery(Guid PurchaseOrderId);
public sealed record GetPurchaseRateHistoryQuery(Guid SupplierPartyId, Guid ProductId);
public sealed record ListPayablesQuery(int Page, int PageSize, string? Search, string? Due, bool MsmeOnly, Guid? SupplierId, Guid? BranchId);
public sealed record GetReceiptTolerancesQuery;
public sealed record ListGoodsReceiptsQuery(int Page, int PageSize, string? Status, Guid? SupplierPartyId);
public sealed record GetGoodsReceiptByIdQuery(Guid GoodsReceiptId);

public sealed class ListPurchaseOrdersHandler(ITenantModuleAccess access, IProcurementReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(ListPurchaseOrdersQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M07", "m07.purchase_orders.view", ct);
        var viewScopes = await access.Scopes(actor.UserId, "m07.purchase_orders.view", ct);
        var costScopes = await access.Scopes(actor.UserId, "global.view_cost", ct);
        return ApplicationResult.Ok(await readStore.ListPurchaseOrdersAsync(
            actor.UserId, query.Page, query.PageSize, query.Status, query.SupplierPartyId,
            query.SalesOrderId, viewScopes, costScopes, ct));
    }
}

public sealed class GetPurchaseOrderByIdHandler(ITenantModuleAccess access, IProcurementReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetPurchaseOrderByIdQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M07", "m07.purchase_orders.view", ct);
        var scopeCtx = await readStore.GetPurchaseOrderScopeAsync(query.PurchaseOrderId, ct);
        if (scopeCtx is null || !await access.CanAccess("M07", actor.UserId,
                "m07.purchase_orders.view", scopeCtx.BranchId, null, scopeCtx.OwnerUserId, ct, write: false))
            return ApplicationResult.NotFound();
        var canViewCost = await access.CanAccess("M07", actor.UserId,
            "global.view_cost", scopeCtx.BranchId, null, scopeCtx.OwnerUserId, ct, write: false);
        var canPost = canViewCost && scopeCtx.BranchId.HasValue && await access.CanAccess("M07", actor.UserId,
            IM07SupplierInvoices.Permission, scopeCtx.BranchId, null, scopeCtx.OwnerUserId, ct);
        var canReverse = canViewCost && scopeCtx.BranchId.HasValue && await access.CanAccess("M07", actor.UserId,
            IM07SupplierInvoices.ReversePermission, scopeCtx.BranchId, null, scopeCtx.OwnerUserId, ct);
        var detail = await readStore.GetPurchaseOrderDetailAsync(query.PurchaseOrderId, canViewCost, canPost, canReverse, ct);
        return detail is null ? ApplicationResult.NotFound() : ApplicationResult.Ok(detail);
    }
}

public sealed class ListPayablesHandler(ITenantModuleAccess access, IProcurementReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(ListPayablesQuery query, CancellationToken ct)
    {
        await access.Require("M07", "m07.purchase_orders.view", ct);
        await access.Require("M07", "global.view_cost", ct);
        var actor = await access.CurrentUser(ct);
        var viewScopes = await access.Scopes(actor.UserId, "m07.purchase_orders.view", ct);
        var costScopes = await access.Scopes(actor.UserId, "global.view_cost", ct);
        return ApplicationResult.Ok(await readStore.ListPayablesAsync(actor.UserId, query.Page, query.PageSize,
            query.Search?.Trim(), query.Due, query.MsmeOnly, query.SupplierId, query.BranchId, viewScopes, costScopes, ct));
    }
}

public sealed class GetPurchaseRateHistoryHandler(ITenantModuleAccess access, IProcurementReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetPurchaseRateHistoryQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M07", "global.view_cost", ct);
        var scopes = await access.Scopes(actor.UserId, "global.view_cost", ct);
        if (!scopes.Any(x => x.ScopeType == "All"))
            return ApplicationResult.NotFound();
        return ApplicationResult.Ok(await readStore.GetPurchaseRateHistoryAsync(query.SupplierPartyId, query.ProductId, ct));
    }
}

public sealed class GetReceiptTolerancesHandler(ITenantModuleAccess access, IProcurementReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetReceiptTolerancesQuery _, CancellationToken ct)
    {
        await access.Require("M07", "m07.goods_receipts.view", ct);
        return ApplicationResult.Ok(await readStore.GetReceiptTolerancesAsync(ct));
    }
}

public sealed class ListGoodsReceiptsHandler(ITenantModuleAccess access, IProcurementReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(ListGoodsReceiptsQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M07", "m07.goods_receipts.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m07.goods_receipts.view", ct);
        return ApplicationResult.Ok(await readStore.ListGoodsReceiptsAsync(
            actor.UserId, query.Page, query.PageSize, query.Status, query.SupplierPartyId, scopes, ct));
    }
}

public sealed class GetGoodsReceiptByIdHandler(ITenantModuleAccess access, IProcurementReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetGoodsReceiptByIdQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M07", "m07.goods_receipts.view", ct);
        var scopeCtx = await readStore.GetGoodsReceiptScopeAsync(query.GoodsReceiptId, ct);
        if (scopeCtx is null || !await access.CanAccess("M07", actor.UserId,
                "m07.goods_receipts.view", scopeCtx.BranchId, null, scopeCtx.OwnerUserId, ct, write: false))
            return ApplicationResult.NotFound();
        var detail = await readStore.GetGoodsReceiptDetailAsync(query.GoodsReceiptId, ct);
        return detail is null ? ApplicationResult.NotFound() : ApplicationResult.Ok(detail);
    }
}
