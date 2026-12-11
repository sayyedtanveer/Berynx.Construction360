using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.SalesOrders.Commands.Orders;

public sealed record CreateDirectOrderCommand(M06DirectOrderWrite Request);
public sealed record CreateFromQuotationCommand(Guid QuotationId, M06QuoteOrderWrite Request);
public sealed record ConfirmSalesOrderCommand(Guid OrderId, M06ConfirmWrite Request);
public sealed record HoldSalesOrderCommand(Guid OrderId, M06StatusWrite Request);
public sealed record CancelSalesOrderCommand(Guid OrderId, M06StatusWrite Request);
public sealed record ShortCloseSalesOrderCommand(Guid OrderId, M06StatusWrite Request);
public sealed record ReverseShortCloseSalesOrderCommand(Guid OrderId, M06StatusWrite Request);

public sealed class CreateDirectOrderHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    ISalesOrderWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(CreateDirectOrderCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M06", "m06.orders.create", ct);
        ValidateIdempotency(command.Request.IdempotencyKey);
        return await store.CreateDirectOrderAsync(actor.UserId, tenant.TenantId, command.Request, ct);
    }

    internal static void ValidateIdempotency(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 80)
            throw new ValidationException("A request idempotency key of 1–80 characters is required.");
    }
}

public sealed class CreateFromQuotationHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    ISalesOrderWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(CreateFromQuotationCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M06", "m06.orders.create", ct);
        await access.Require("M05", "m05.quotations.view", ct);
        CreateDirectOrderHandler.ValidateIdempotency(command.Request.IdempotencyKey);
        var subject = actor.ProviderSubject ?? actor.UserId.ToString();
        return await store.CreateFromQuotationAsync(actor.UserId, tenant.TenantId, subject, command.QuotationId, command.Request, ct);
    }
}

public sealed class ConfirmSalesOrderHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    ISalesOrderWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(ConfirmSalesOrderCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M06", "m06.orders.confirm", ct);
        return await store.ConfirmOrderAsync(actor.UserId, tenant.TenantId, command.OrderId, command.Request, ct);
    }
}

public sealed class HoldSalesOrderHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    ISalesOrderWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(HoldSalesOrderCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M06", "m06.orders.hold", ct);
        if (string.IsNullOrWhiteSpace(command.Request.Reason))
            throw new ValidationException("A reason is required to put an order on hold.");
        return await store.HoldOrderAsync(actor.UserId, tenant.TenantId, command.OrderId, command.Request, ct);
    }
}

public sealed class CancelSalesOrderHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    ISalesOrderWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(CancelSalesOrderCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M06", "m06.orders.cancel", ct);
        if (string.IsNullOrWhiteSpace(command.Request.Reason))
            throw new ValidationException("A cancellation reason is required.");
        return await store.CancelOrderAsync(actor.UserId, tenant.TenantId, command.OrderId, command.Request, ct);
    }
}

public sealed class ShortCloseSalesOrderHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    ISalesOrderWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(ShortCloseSalesOrderCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M06", "m06.orders.short_close", ct);
        if (string.IsNullOrWhiteSpace(command.Request.Reason))
            throw new ValidationException("A short-close reason is required.");
        return await store.ShortCloseOrderAsync(actor.UserId, tenant.TenantId, command.OrderId, command.Request, ct);
    }
}

public sealed class ReverseShortCloseSalesOrderHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    ISalesOrderWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(ReverseShortCloseSalesOrderCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M06", "m06.orders.short_close.reverse", ct);
        if (string.IsNullOrWhiteSpace(command.Request.Reason))
            throw new ValidationException("An approver reason is required to reverse a short-close.");
        return await store.ReverseShortCloseAsync(actor.UserId, tenant.TenantId, command.OrderId, command.Request, ct);
    }
}
