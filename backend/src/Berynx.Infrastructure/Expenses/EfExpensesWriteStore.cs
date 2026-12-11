using System.Text.Json;
using Berynx.Application.Accounting;
using Berynx.Application.Common;
using Berynx.Application.Expenses;
using Berynx.Application.IdentityAccess;
using Berynx.Application.Tenancy;
using Berynx.Domain.Accounting;
using Berynx.Domain.Expenses;
using Berynx.Domain.Expenses.Policies;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Onboarding;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Expenses;

public sealed class EfExpensesWriteStore(
    BerynxDbContext db,
    ITenantModuleAccess access,
    IM02ApprovalEngine approvals,
    IM12PostingEngine posting) : IExpensesWriteStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ApplicationResult> CreateCategoryAsync(
        Guid tenantId, M14CategoryRequest request, CancellationToken ct)
    {
        var tenant = await db.Set<Tenant>().SingleAsync(x => x.TenantId == tenantId, ct);
        var setup = OnboardingStore.Decode(tenant);
        if (!(setup.Ledgers ?? []).Any(x =>
                x.Code.Equals(request.ExpenseLedgerCode.Trim(), StringComparison.OrdinalIgnoreCase)))
            return ApplicationResult.Conflict(new { detail = "Expense ledger code is not configured in tenant setup." });

        var name = request.Name.Trim();
        if (await db.Set<M14ExpenseCategory>().AnyAsync(x => x.Name == name, ct))
            return ApplicationResult.Conflict(new { detail = "An expense category with this name already exists." });

        var category = new M14ExpenseCategory
        {
            TenantId = tenantId,
            CategoryId = Guid.NewGuid(),
            Name = name,
            Type = request.Type,
            ApprovalThreshold = request.ApprovalThreshold,
            ExpenseLedgerCode = request.ExpenseLedgerCode.Trim()
        };
        db.Add(category);
        await db.SaveChangesAsync(ct);

        return ApplicationResult.Created(
            $"/api/v1/m14/categories/{category.CategoryId}",
            new { category.CategoryId, category.Name, category.Type, category.ApprovalThreshold });
    }

    public async Task<ApplicationResult> CreateExpenseAsync(
        Guid tenantId, Guid actorUserId, M14CreateExpenseRequest request, CancellationToken ct)
    {
        var existing = await db.Set<M14Expense>().SingleOrDefaultAsync(
            x => x.IdempotencyKey == request.IdempotencyKey, ct);
        if (existing is not null)
        {
            if (existing.Amount != request.Amount || existing.CategoryId != request.CategoryId ||
                existing.BranchId != request.BranchId || existing.Description != request.Description.Trim())
                return ApplicationResult.Conflict(new { detail = "Idempotency key was already used for another expense." });
            return ApplicationResult.Ok(new { existing.ExpenseId, existing.Status, idempotent = true });
        }

        var category = await db.Set<M14ExpenseCategory>().SingleOrDefaultAsync(
            x => x.CategoryId == request.CategoryId && x.IsActive, ct);
        if (category is null)
            return ApplicationResult.NotFound(new { detail = "Expense category is not configured." });
        if (category.Type == "Other income")
            return ApplicationResult.Conflict(new { detail = "Other income/capital-introduced capture is not part of the expense workflow yet." });
        if (request.ReverseCharge)
            return ApplicationResult.Conflict(new { detail = "Reverse-charge expense posting is unavailable until GST and shared tax posting are integrated." });

        var expense = new M14Expense
        {
            TenantId = tenantId,
            ExpenseId = Guid.NewGuid(),
            BranchId = request.BranchId,
            CategoryId = request.CategoryId,
            VendorPartyId = request.VendorPartyId,
            SiteId = request.SiteId,
            SalesOrderId = request.SalesOrderId,
            TripId = request.TripId,
            ExpenseDate = request.ExpenseDate,
            Amount = request.Amount,
            Description = request.Description.Trim(),
            PaidFromLedgerCode = request.PaidFromLedgerCode.Trim(),
            EmployeePaid = request.EmployeePaid,
            SupplierGstin = request.SupplierGstin?.Trim() ?? "",
            SupplierBillNumber = request.SupplierBillNumber?.Trim() ?? "",
            GstAmount = request.GstAmount,
            ItcEligible = request.ItcEligible,
            ReverseCharge = request.ReverseCharge,
            AttachmentReference = request.AttachmentReference?.Trim() ?? "",
            IdempotencyKey = request.IdempotencyKey.Trim(),
            CreatedByUserId = actorUserId,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.Add(expense);
        await db.SaveChangesAsync(ct);

        if (category.ApprovalThreshold is { } threshold && expense.Amount > threshold)
        {
            using var snapshotDocument = JsonDocument.Parse(JsonSerializer.Serialize(expense, Json));
            try
            {
                expense.ApprovalRequestId = await approvals.Submit(new ApprovalSubmission(
                    "M14Expense", expense.ExpenseId, expense.BranchId, null, actorUserId,
                    expense.Amount, null, null, null, snapshotDocument.RootElement.Clone()), ct);
            }
            catch (M02NoEligibleApproverException)
            {
                return ApplicationResult.Conflict(new
                {
                    detail = "No separate authorized user can approve this expense for the selected branch. Ask a Company Admin to check the approver assignment, branch access and approval permissions in Approval rules."
                });
            }
            if (expense.ApprovalRequestId is null)
                return ApplicationResult.Conflict(new
                {
                    detail = "This expense exceeds the category threshold. Ask a Company Admin to configure a matching expense approval rule in Approval rules and assign a separate authorized approver for this branch."
                });
            expense.Status = "Pending approval";
        }
        else
        {
            expense.Status = "Approved";
        }

        db.Add(new M14ExpenseEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            ExpenseId = expense.ExpenseId,
            ActorUserId = actorUserId,
            EventType = "Created",
            Detail = JsonSerializer.Serialize(new { expense.Status, expense.Amount, expense.CategoryId }),
            OccurredAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return ApplicationResult.Created(
            $"/api/v1/m14/expenses/{expense.ExpenseId}",
            new { expense.ExpenseId, expense.Status, expense.ApprovalRequestId });
    }

    public async Task<ApplicationResult> SyncApprovalAsync(
        Guid tenantId, Guid actorUserId, Guid expenseId, CancellationToken ct)
    {
        var expense = await db.Set<M14Expense>().SingleOrDefaultAsync(x => x.ExpenseId == expenseId, ct);
        if (expense is null) return ApplicationResult.NotFound();

        var scopes = await access.Scopes(actorUserId, "m14.expenses.view", ct);
        if (!scopes.Any(x => x.ScopeType == "All" ||
                             x.ScopeType == "Branch" && x.ScopeId == expense.BranchId))
            return ApplicationResult.Forbid();

        if (expense.Status != "Pending approval" || expense.ApprovalRequestId is null)
            return ApplicationResult.Conflict(new { detail = "Expense has no pending approval to synchronize." });

        var approval = await db.Set<M02ApprovalRequest>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.RequestId == expense.ApprovalRequestId, ct);
        if (approval is null)
            return ApplicationResult.Conflict(new { detail = "Linked approval request was not found." });

        if (approval.Status is not ("Approved" or "Rejected"))
            return ApplicationResult.Ok(new { expenseStatus = expense.Status, approvalStatus = approval.Status });

        expense.Status = approval.Status;
        expense.ApprovalComment = approval.Status;
        db.Add(new M14ExpenseEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            ExpenseId = expense.ExpenseId,
            ActorUserId = actorUserId,
            EventType = "ApprovalSynchronized",
            Detail = JsonSerializer.Serialize(new { approval.Status, approval.RequestId }),
            OccurredAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);

        return ApplicationResult.Ok(new { expense.Status });
    }

    public async Task<ApplicationResult> PostExpenseAsync(
        Guid tenantId, Guid actorUserId, Guid expenseId, CancellationToken ct)
    {
        var expense = await db.Set<M14Expense>().SingleOrDefaultAsync(x => x.ExpenseId == expenseId, ct);
        if (expense is null) return ApplicationResult.NotFound();

        var scopes = await access.Scopes(actorUserId, "m14.expenses.post", ct);
        if (!scopes.Any(x => x.ScopeType == "All" ||
                             x.ScopeType == "Branch" && x.ScopeId == expense.BranchId))
            return ApplicationResult.Forbid();

        ExpensePolicy.RequirePostable(expense);
        var category = await db.Set<M14ExpenseCategory>().SingleAsync(x => x.CategoryId == expense.CategoryId, ct);
        var amountExGst = expense.Amount - expense.GstAmount;
        var lines = new List<M12LineDraft>
        {
            new(category.ExpenseLedgerCode, null, expense.BranchId, expense.SiteId,
                expense.SalesOrderId, expense.TripId, expense.Description, amountExGst, 0m),
            new(expense.PaidFromLedgerCode, expense.VendorPartyId, expense.BranchId, expense.SiteId,
                expense.SalesOrderId, expense.TripId, expense.Description, 0m, expense.Amount)
        };
        if (expense.GstAmount > 0 && expense.ItcEligible)
            return ApplicationResult.Conflict(new { detail = "GST ITC posting is unavailable until M13 and the shared tax-account mapping are complete." });
        if (expense.GstAmount > 0)
            lines[0] = lines[0] with { Debit = expense.Amount };

        var posted = await posting.PostAsync(new M12PostCommand(
            tenantId, actorUserId, expense.BranchId, expense.ExpenseDate,
            "Expense", "M14", expense.ExpenseId, $"M14-expense:{expense.ExpenseId}",
            expense.Description, lines, IsManual: false), ct);

        expense.Status = "Posted";
        expense.VoucherId = posted.VoucherId;
        expense.PostedAt = DateTimeOffset.UtcNow;
        db.Add(new M14ExpenseEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            ExpenseId = expense.ExpenseId,
            ActorUserId = actorUserId,
            EventType = "Posted",
            Detail = JsonSerializer.Serialize(new { posted.VoucherId, posted.Number, posted.TotalDebit }),
            OccurredAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);

        return ApplicationResult.Ok(new
        {
            expense.ExpenseId,
            expense.Status,
            expense.VoucherId,
            voucherNumber = posted.Number
        });
    }
}
