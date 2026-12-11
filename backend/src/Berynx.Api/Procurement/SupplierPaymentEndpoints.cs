using Berynx.Api.Common;
using Berynx.Application.Procurement;
using Berynx.Application.Tenancy;

namespace Berynx.Api.Procurement;

public static class SupplierPaymentEndpoints
{
    public static void MapSupplierPaymentEndpoints(this RouteGroupBuilder procurement)
    {
        var api = procurement.MapGroup("/supplier-payments");
        api.MapGet("/", async (ITenantModuleAccess access, IM07SupplierPayments payments, CancellationToken ct,
            Guid? branchId, Guid? supplierId, int page = 1) =>
        {
            await access.Require("M07", IM07SupplierPayments.ViewPermission, ct);
            await access.Require("M07", "global.view_cost", ct);
            return (await payments.List((await access.CurrentUser(ct)).UserId, branchId, supplierId, page, ct)).ToHttpResult();
        });
        api.MapGet("/options", async (ITenantModuleAccess access, IM07SupplierPayments payments, CancellationToken ct) =>
        {
            await access.Require("M07", IM07SupplierPayments.PostPermission, ct);
            return (await payments.Options((await access.CurrentUser(ct)).UserId, ct)).ToHttpResult();
        });
        api.MapPost("/", async (SupplierPaymentWrite request, ITenantModuleAccess access, ICurrentTenantContext tenant,
            IM07SupplierPayments payments, CancellationToken ct) =>
        {
            await access.Require("M07", IM07SupplierPayments.PostPermission, ct);
            await access.RequireModule("M12", true, ct);
            return (await payments.PostPayment((await access.CurrentUser(ct)).UserId, tenant.TenantId, request, ct)).ToHttpResult();
        });
        api.MapPost("/preview", async (SupplierPaymentPreview request, ITenantModuleAccess access,
            IM07SupplierPayments payments, CancellationToken ct) =>
        {
            await access.Require("M07", IM07SupplierPayments.PostPermission, ct);
            return (await payments.PreviewPayment((await access.CurrentUser(ct)).UserId, request, ct)).ToHttpResult();
        });
        api.MapPost("/{paymentId:guid}/apply-advance", async (Guid paymentId, SupplierAdvanceApply request,
            ITenantModuleAccess access, ICurrentTenantContext tenant, IM07SupplierPayments payments, CancellationToken ct) =>
        {
            await access.Require("M07", IM07SupplierPayments.PostPermission, ct);
            await access.RequireModule("M12", true, ct);
            return (await payments.ApplyAdvance((await access.CurrentUser(ct)).UserId, tenant.TenantId, paymentId, request, ct)).ToHttpResult();
        });
        api.MapPost("/{paymentId:guid}/reverse", async (Guid paymentId, SupplierPaymentReverse request,
            ITenantModuleAccess access, ICurrentTenantContext tenant, IM07SupplierPayments payments, CancellationToken ct) =>
        {
            await access.Require("M07", IM07SupplierPayments.ReversePermission, ct);
            await access.RequireModule("M12", true, ct);
            return (await payments.ReversePayment((await access.CurrentUser(ct)).UserId, tenant.TenantId, paymentId, request, ct)).ToHttpResult();
        });
        procurement.MapGet("/settings/supplier-withholding", async (ITenantModuleAccess access,
            IM07SupplierPayments payments, CancellationToken ct) =>
        {
            if (await WithholdingAdmin(access, ct) is null) return Results.Forbid();
            return (await payments.WithholdingRules(ct)).ToHttpResult();
        });
        procurement.MapPost("/settings/supplier-withholding", async (SupplierWithholdingRuleWrite request,
            ITenantModuleAccess access, ICurrentTenantContext tenant, IM07SupplierPayments payments, CancellationToken ct) =>
        {
            var actorId = await WithholdingAdmin(access, ct);
            if (!actorId.HasValue) return Results.Forbid();
            return (await payments.AddWithholdingRule(actorId.Value, tenant.TenantId, request, ct)).ToHttpResult();
        });
    }

    private static async Task<Guid?> WithholdingAdmin(ITenantModuleAccess access, CancellationToken ct)
    {
        await access.Require("M07", IM07SupplierPayments.ConfigurePermission, ct);
        var actor = await access.CurrentUser(ct);
        var scopes = await access.Scopes(actor.UserId, IM07SupplierPayments.ConfigurePermission, ct);
        return scopes.Any(x => x.ScopeType == "All") ? actor.UserId : null;
    }
}
