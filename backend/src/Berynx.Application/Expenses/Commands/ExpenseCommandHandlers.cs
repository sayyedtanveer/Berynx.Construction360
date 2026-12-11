using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;
using Berynx.Domain.Expenses.Policies;

namespace Berynx.Application.Expenses.Commands;

public sealed record CreateExpenseCategoryCommand(M14CategoryRequest Request);
public sealed record CreateExpenseCommand(M14CreateExpenseRequest Request);
public sealed record SyncExpenseApprovalCommand(Guid ExpenseId);
public sealed record PostExpenseCommand(Guid ExpenseId);

public sealed class ExpenseCommandHandlers(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IExpensesWriteStore writeStore)
{
    public async Task<ApplicationResult> Handle(CreateExpenseCategoryCommand command, CancellationToken ct)
    {
        await access.CurrentUser(ct);
        await access.Require("M14", "m14.categories.manage", ct);
        var request = command.Request;
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 120 ||
            !ExpensePolicy.IsCategoryType(request.Type) ||
            request.ApprovalThreshold is < 0 ||
            string.IsNullOrWhiteSpace(request.ExpenseLedgerCode))
            throw new ValidationException("Category details are invalid.");
        return await writeStore.CreateCategoryAsync(tenant.TenantId, request, ct);
    }

    public async Task<ApplicationResult> Handle(CreateExpenseCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M14", "m14.expenses.create", ct);
        var request = command.Request;
        if (request.BranchId == Guid.Empty || request.CategoryId == Guid.Empty ||
            request.Amount <= 0 || decimal.Round(request.Amount, 2) != request.Amount ||
            string.IsNullOrWhiteSpace(request.Description) ||
            string.IsNullOrWhiteSpace(request.PaidFromLedgerCode) ||
            string.IsNullOrWhiteSpace(request.IdempotencyKey) || request.IdempotencyKey.Length > 100)
            throw new ValidationException("Required expense fields are invalid.");
        var scopes = await access.Scopes(actor.UserId, "m14.expenses.create", ct);
        if (!scopes.Any(x => x.ScopeType == "All" ||
                             x.ScopeType == "Branch" && x.ScopeId == request.BranchId))
            return ApplicationResult.Forbid();
        if (request.GstAmount < 0 || request.GstAmount > request.Amount)
            throw new ValidationException("GST amount must be between zero and the gross amount.");
        return await writeStore.CreateExpenseAsync(tenant.TenantId, actor.UserId, request, ct);
    }

    public async Task<ApplicationResult> Handle(SyncExpenseApprovalCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M14", "m14.expenses.view", ct);
        return await writeStore.SyncApprovalAsync(tenant.TenantId, actor.UserId, command.ExpenseId, ct);
    }

    public async Task<ApplicationResult> Handle(PostExpenseCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M14", "m14.expenses.post", ct);
        return await writeStore.PostExpenseAsync(tenant.TenantId, actor.UserId, command.ExpenseId, ct);
    }
}
