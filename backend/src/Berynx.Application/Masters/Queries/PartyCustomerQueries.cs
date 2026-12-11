using System.ComponentModel.DataAnnotations;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Masters.Queries;

public sealed record ListPartiesQuery(string? Role, string? Search);
public sealed record GetMasterCapabilitiesQuery;
public sealed record FindPartyDuplicatesQuery(Guid PartyId);
public sealed record FindPartyMobileDuplicatesQuery(string Mobile);
public sealed record GetCustomer360Query(Guid PartyId);
public sealed record EvaluateCreditQuery(Guid PartyId, decimal? Amount);
public sealed record ListPartyBankAccountsQuery(Guid PartyId);
public sealed record GetPartyBankAccountAuditQuery(Guid PartyId);

public sealed class PartyCustomerQueryHandlers(
    IMasterService masters,
    IMastersReadStore readStore,
    M03CreditEvaluationService creditEvaluation,
    ICurrentTenantContext tenant)
{
    public async Task<object> Handle(ListPartiesQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.ListParties(query.Role, query.Search, ct);
    }

    public async Task<MasterCapabilitiesDto> Handle(GetMasterCapabilitiesQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        return new MasterCapabilitiesDto(
            await masters.HasTenantWidePermission(user.UserId, "masters.create", ct),
            await masters.HasTenantWidePermission(user.UserId, "masters.edit", ct),
            await masters.HasTenantWidePermission(user.UserId, "masters.deactivate", ct),
            await masters.HasTenantWidePermission(user.UserId, "audit.view", ct));
    }

    public async Task<object> Handle(FindPartyDuplicatesQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.FindPartyDuplicates(query.PartyId, ct);
    }

    public async Task<object> Handle(FindPartyMobileDuplicatesQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.FindPartyMobileDuplicates(query.Mobile, ct);
    }

    public async Task<object> Handle(GetCustomer360Query query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.GetCustomer360(query.PartyId, user, ct);
    }

    public async Task<object> Handle(EvaluateCreditQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        if (query.Amount is < 0)
            throw new ValidationException("Proposed amount cannot be negative.");
        var assessment = await creditEvaluation.Evaluate(
            query.PartyId,
            query.Amount ?? 0m,
            await masters.HasTenantWidePermission(user.UserId, "credit.override", ct),
            ct);
        return assessment.Decision;
    }

    public async Task<object> Handle(ListPartyBankAccountsQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.ListPartyBankAccounts(query.PartyId, tenant.TenantId, ct);
    }

    public async Task<object> Handle(GetPartyBankAccountAuditQuery query, CancellationToken ct)
    {
        var user = await masters.Require("audit.view", ct);
        await masters.RequireTenantWide(user, "audit.view", ct);
        return await readStore.PartyBankAccountAudit(query.PartyId, ct);
    }
}
