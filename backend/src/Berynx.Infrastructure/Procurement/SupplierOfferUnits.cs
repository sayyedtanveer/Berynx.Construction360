using Berynx.Domain.Masters;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Procurement;

public static class SupplierOfferUnits
{
    public static async Task<object> PurchaseHistory(BerynxDbContext db, Guid branch, Guid supplier, Guid product, CancellationToken ct) =>
        await PurchaseCostEvidence.RecentRates(db, branch, DateTimeOffset.UtcNow)
            .Where(x => x.SupplierId == supplier && x.ProductId == product)
            .Take(5).Select(x => new { x.InvoiceId, x.InvoiceDate, x.VoucherId, x.Unit, x.Rate }).ToArrayAsync(ct);

    public static Task<M03UnitConversion[]> Read(BerynxDbContext db, string[] units, CancellationToken ct) =>
        db.Set<M03UnitConversion>().AsNoTracking().Where(x => x.IsActive &&
            units.Contains(x.FromUnitCode) && units.Contains(x.ToUnitCode)).ToArrayAsync(ct);

    public static decimal? Factor(string from, string to, IReadOnlyList<M03UnitConversion> conversions)
    {
        if (from == to) return 1m;
        var matches = conversions.Where(x => x.FromUnitCode == from && x.ToUnitCode == to ||
            x.FromUnitCode == to && x.ToUnitCode == from).ToArray();
        if (matches.Length != 1 || matches[0].ToUnitsPerFromUnit <= 0) return null;
        return matches[0].FromUnitCode == from ? matches[0].ToUnitsPerFromUnit : 1m / matches[0].ToUnitsPerFromUnit;
    }
}
