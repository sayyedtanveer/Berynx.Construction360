using Berynx.Application.Masters;
using Berynx.Application.Tenancy;
using Berynx.Domain.Receivables;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Persistence;
using Berynx.Infrastructure.Receivables;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Api.Masters;

public sealed class M03CreditFactsProvider(BerynxDbContext db, ITenantModuleAccess access) : IM03CreditFactsProvider
{
    public async Task<M03CreditFacts> GetFacts(Guid customerPartyId, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        try
        {
            foreach (var (module, permission) in new[] { ("M06","m06.orders.view"), ("M10","m10.invoices.view"), ("M11","m11.receipts.view") })
                if (!await access.CanAccess(module, actor.UserId, permission, null, null, null, ct, write: false))
                    return Unavailable();
        }
        catch (UnauthorizedAccessException) { return Unavailable(); }

        var invoices = await EfReceivablesReadStore.ReadOpenInvoices(db, customerPartyId, null, [("All", null)], ct);
        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);
        var overdue = invoices.Where(x => x.DueDate < today).ToArray();
        var orders = db.Set<M06SalesOrder>().Where(x => x.CustomerPartyId == customerPartyId &&
            (x.Status == "Confirmed" || x.Status == "In fulfilment" || x.Status == "On hold"));
        var lines = await db.Set<M06SalesOrderLine>().AsNoTracking()
            .Where(x => orders.Any(o => o.SalesOrderId == x.SalesOrderId)).ToListAsync(ct);
        var advance = await db.Set<M11Receipt>().Where(x => x.CustomerPartyId == customerPartyId && x.Status == "Posted")
            .SumAsync(x => x.AdvanceAmount - x.AdvanceRefundedAmount, ct);
        return new M03CreditFacts(true, invoices.Sum(x => x.Outstanding), overdue.Sum(x => x.Outstanding),
            overdue.Length == 0 ? 0 : today.DayNumber - overdue.Min(x => x.DueDate!.Value.DayNumber))
        { UndeliveredConfirmedOrders = lines.Sum(x => x.PendingValue()), UnallocatedAdvances = advance };
    }

    private static M03CreditFacts Unavailable() => new(false, null, null, null,
        "Tenant-wide order, invoice and receipt access is required for complete credit exposure.");
}
