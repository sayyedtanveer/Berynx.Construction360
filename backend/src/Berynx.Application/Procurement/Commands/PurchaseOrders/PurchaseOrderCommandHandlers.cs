using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Procurement.Commands.PurchaseOrders;

public sealed record CreatePurchaseOrderCommand(M07PurchaseOrderWrite Request);
public sealed record RequestPurchaseOrderApprovalCommand(Guid PurchaseOrderId, M07VersionWrite Request);
public sealed record ReleasePurchaseOrderCommand(Guid PurchaseOrderId, M07VersionWrite Request);
public sealed record RecordSupplierAcknowledgementCommand(Guid PurchaseOrderId, M07VersionWrite Request);
public sealed record CancelPurchaseOrderCommand(Guid PurchaseOrderId, M07VersionWrite Request);
public sealed record ClosePurchaseOrderCommand(Guid PurchaseOrderId, M07VersionWrite Request);

public sealed class CreatePurchaseOrderHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IProcurementWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(CreatePurchaseOrderCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M07", "m07.purchase_orders.create", ct);
        ValidatePurchaseOrder(command.Request);
        return await store.CreatePurchaseOrderAsync(actor.UserId, tenant.TenantId, command.Request, ct);
    }

    private static void ValidatePurchaseOrder(M07PurchaseOrderWrite request)
    {
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey) || request.IdempotencyKey.Length > 100)
            throw new ValidationException("An idempotency key of 1–100 characters is required.");
        if (request.BranchId == Guid.Empty || request.SupplierPartyId == Guid.Empty)
            throw new ValidationException("Branch and supplier are required.");
        if (request.OrderDate < DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)) ||
            request.OrderDate > DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)))
            throw new ValidationException("Purchase order date is outside the permitted date range.");
        if (request.Lines is null || request.Lines.Length is 0 or > 100 ||
            request.Charges is null || request.Charges.Length > 100)
            throw new ValidationException("A purchase order requires 1–100 lines and up to 100 charges.");
        if (string.IsNullOrWhiteSpace(request.PaymentTerms) || request.PaymentTerms.Length > 1000 ||
            string.IsNullOrWhiteSpace(request.DeliveryTerms) || request.DeliveryTerms.Length > 1000 ||
            request.Notes?.Length > 4000)
            throw new ValidationException("Purchase-order terms or notes exceed their limits.");
        if (request.Lines.Any(x => x.ProductId == Guid.Empty || x.Quantity <= 0 ||
                decimal.Round(x.Quantity, 3) != x.Quantity || x.Rate <= 0 ||
                decimal.Round(x.Rate, 4) != x.Rate) ||
            request.Lines.Select(x => x.SourceSalesOrderLineId).Where(x => x is not null).Distinct().Count() !=
                request.Lines.Count(x => x.SourceSalesOrderLineId is not null))
            throw new ValidationException("Purchase lines require positive quantity, rate, and unique source order lines.");
        if (request.Charges.Any(x => string.IsNullOrWhiteSpace(x.Description) ||
                x.Description.Length > 240 || x.Amount < 0 || decimal.Round(x.Amount, 2) != x.Amount ||
                x.GstPercent is < 0 or > 100))
            throw new ValidationException("Purchase-order charges are invalid.");
    }
}

public sealed class RequestPurchaseOrderApprovalHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IProcurementWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(RequestPurchaseOrderApprovalCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M07", "m07.purchase_orders.submit", ct);
        return await store.RequestPurchaseOrderApprovalAsync(actor.UserId, tenant.TenantId, command.PurchaseOrderId, command.Request, ct);
    }
}

public sealed class ReleasePurchaseOrderHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IProcurementWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(ReleasePurchaseOrderCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M07", "m07.purchase_orders.approve", ct);
        return await store.ReleasePurchaseOrderAsync(actor.UserId, tenant.TenantId, command.PurchaseOrderId, command.Request, ct);
    }
}

public sealed class RecordSupplierAcknowledgementHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IProcurementWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(RecordSupplierAcknowledgementCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M07", "m07.purchase_orders.send", ct);
        return await store.RecordSupplierAcknowledgementAsync(actor.UserId, tenant.TenantId, command.PurchaseOrderId, command.Request, ct);
    }
}

public sealed class CancelPurchaseOrderHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IProcurementWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(CancelPurchaseOrderCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M07", "m07.purchase_orders.cancel", ct);
        if (string.IsNullOrWhiteSpace(command.Request.Reason) || command.Request.Reason.Trim().Length > 1000)
            throw new ValidationException("A reason up to 1,000 characters is required.");
        return await store.CancelPurchaseOrderAsync(actor.UserId, tenant.TenantId, command.PurchaseOrderId, command.Request, ct);
    }
}

public sealed class ClosePurchaseOrderHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IProcurementWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(ClosePurchaseOrderCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M07", "m07.purchase_orders.close", ct);
        if (string.IsNullOrWhiteSpace(command.Request.Reason) || command.Request.Reason.Trim().Length > 1000)
            throw new ValidationException("A reason up to 1,000 characters is required.");
        return await store.ClosePurchaseOrderAsync(actor.UserId, tenant.TenantId, command.PurchaseOrderId, command.Request, ct);
    }
}
