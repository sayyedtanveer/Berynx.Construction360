using Berynx.Application.Expenses;
using Berynx.Domain.Expenses;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Expenses;

public sealed class EfExpensesReadStore(BerynxDbContext db) : IExpensesReadStore
{
    public async Task<IReadOnlyList<object>> ListCategoriesAsync(CancellationToken ct)
        => await db.Set<M14ExpenseCategory>().AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => (object)new { x.CategoryId, x.Name, x.Type, x.ApprovalThreshold })
            .ToListAsync(ct);

    public async Task<IReadOnlyList<object>> ListExpensesAsync(
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes,
        CancellationToken ct)
    {
        var query = from expense in db.Set<M14Expense>().AsNoTracking()
                    join category in db.Set<M14ExpenseCategory>().AsNoTracking()
                        on new { expense.TenantId, expense.CategoryId } equals new { category.TenantId, category.CategoryId }
                    select new
                    {
                        expense.ExpenseId, expense.BranchId, expense.ExpenseDate, expense.Status,
                        expense.Amount, expense.Description, expense.SiteId, expense.SalesOrderId,
                        expense.TripId, expense.EmployeePaid, expense.SupplierBillNumber,
                        expense.VoucherId, category.Name, category.Type
                    };

        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            query = query.Where(x => branches.Contains(x.BranchId));
        }

        return await query
            .OrderByDescending(x => x.ExpenseDate)
            .Take(500)
            .Select(x => (object)x)
            .ToListAsync(ct);
    }
}
