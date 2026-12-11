using Berynx.Application.Common;

namespace Berynx.Application.Expenses;

public interface IExpensesWriteStore
{
    Task<ApplicationResult> CreateCategoryAsync(
        Guid tenantId, M14CategoryRequest request, CancellationToken ct);

    Task<ApplicationResult> CreateExpenseAsync(
        Guid tenantId, Guid actorUserId, M14CreateExpenseRequest request, CancellationToken ct);

    Task<ApplicationResult> SyncApprovalAsync(
        Guid tenantId, Guid actorUserId, Guid expenseId, CancellationToken ct);

    Task<ApplicationResult> PostExpenseAsync(
        Guid tenantId, Guid actorUserId, Guid expenseId, CancellationToken ct);
}
