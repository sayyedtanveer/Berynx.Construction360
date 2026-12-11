using Berynx.Application.Invoicing;
using Berynx.Domain.Delivery;
using Berynx.Domain.DeliveryChallans;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Receivables;
using Berynx.Domain.Tenancy;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Invoicing;

public sealed class EfInvoiceReadStore(BerynxDbContext db) : IInvoiceReadStore
{
    public async Task<object> GetEligibleChallansAsync(
        Guid? branchId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var query = BillableChallansQuery.Eligible(db);
        if (branchId is { } branch) query = query.Where(x => x.BranchId == branch);
        query = ApplyBranchScope(query, scopes);
        var items = await query
            .Join(db.Set<M03Party>().AsNoTracking(), challan => challan.CustomerPartyId,
                party => party.PartyId, (challan, party) => new { challan, party })
            .Join(db.Set<M08Trip>().AsNoTracking(), x => x.challan.TripId,
                trip => trip.TripId, (x, trip) => new
                {
                    x.challan.ChallanId, x.challan.Number, x.challan.ChallanDate, x.challan.BranchId,
                    x.challan.CustomerPartyId, x.party.BillingMode,
                    x.party.TcsApplicable, x.party.TcsExemptionReference, x.party.TcsExemptionValidUntil,
                    x.challan.CustomerNameSnapshot, x.challan.SiteId, x.challan.SiteAddressSnapshot,
                    x.challan.OrderNumberSnapshot, x.challan.ProductNameSnapshot, x.challan.DeliveredQuantity,
                    x.challan.DeliveredValueSnapshot, x.challan.EvidenceState,
                    x.challan.TripId, trip.WaitingCharge, trip.PartLoadCharge
                }).OrderBy(x => x.ChallanDate).ToListAsync(ct);
        var pendingQuery = ApplyBranchScope(
            db.Set<M09DeliveryChallan>().AsNoTracking().Where(x => x.Status == "Unverified"), scopes);
        return new { items, pendingVerification = await pendingQuery.CountAsync(ct) };
    }

    public async Task<object> ListInvoicesAsync(
        string? status, Guid? branchId, int page, int pageSize,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var query = db.Set<M10Invoice>().AsNoTracking().AsQueryable();
        if (branchId is { } branch) query = query.Where(x => x.BranchId == branch);
        query = ApplyBranchScope(query, scopes);

        var postedAllocations =
            from alloc in db.Set<M11ReceiptAllocation>().AsNoTracking()
            join receipt in db.Set<M11Receipt>().AsNoTracking()
                on new { alloc.TenantId, alloc.ReceiptId } equals new { receipt.TenantId, receipt.ReceiptId }
            where receipt.Status == "Posted"
            group alloc by alloc.InvoiceId into g
            select new { InvoiceId = g.Key, Amount = g.Sum(x => x.Amount) };

        var collectionQuery =
            from invoice in query
            join paid in postedAllocations on invoice.InvoiceId equals paid.InvoiceId into paidRows
            from paid in paidRows.DefaultIfEmpty()
            select new { Invoice = invoice, PaidAmount = (paid == null ? 0m : paid.Amount) + db.Set<M11Receipt>()
                .Where(r => r.WriteOffInvoiceId == invoice.InvoiceId && r.WriteOffVoucherId != null).Sum(r => r.WrittenOffAmount ?? 0m) };
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        if (status == "Paid")
        {
            collectionQuery = collectionQuery.Where(x =>
                x.Invoice.Status == "Posted" && x.PaidAmount >= x.Invoice.TotalAmount);
        }
        else if (status == "Overdue")
        {
            collectionQuery = collectionQuery.Where(x =>
                x.Invoice.Status == "Posted" && x.Invoice.DueDate.HasValue &&
                x.Invoice.DueDate.Value < today && x.PaidAmount < x.Invoice.TotalAmount);
        }
        else if (!string.IsNullOrWhiteSpace(status))
        {
            collectionQuery = collectionQuery.Where(x => x.Invoice.Status == status);
        }

        var total = await collectionQuery.CountAsync(ct);
        var invoiceRows = await collectionQuery.OrderByDescending(x => x.Invoice.InvoiceDate)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new
            {
                x.Invoice.InvoiceId, x.Invoice.Number, x.Invoice.InvoiceDate, x.Invoice.DueDate,
                x.Invoice.Status, x.Invoice.InvoiceType, x.Invoice.CustomerNameSnapshot,
                x.Invoice.BillingModeSnapshot,
                x.Invoice.TaxableAmount, x.Invoice.TotalAmount, x.Invoice.TaxTreatment,
                x.Invoice.EInvoiceStatus, x.Invoice.DisputeHold, x.Invoice.Version,
                amountPaid = x.PaidAmount
            }).ToListAsync(ct);
        var invoices = invoiceRows.Select(x => new
        {
            x.InvoiceId, x.Number, x.InvoiceDate, x.DueDate, x.Status, x.InvoiceType,
            x.CustomerNameSnapshot, x.TaxableAmount, x.TotalAmount, x.TaxTreatment,
            x.BillingModeSnapshot,
            x.EInvoiceStatus, x.DisputeHold, x.Version, x.amountPaid,
            outstanding = M10Rules.Outstanding(x.TotalAmount, x.amountPaid),
            collectionStatus = M10Rules.CollectionStatus(
                x.Status, x.DueDate, x.TotalAmount, x.amountPaid, today)
        }).ToArray();
        return new { items = invoices, total, page, pageSize };
    }

    public async Task<InvoiceDetailReadModel?> GetInvoiceDetailAsync(Guid invoiceId, CancellationToken ct)
    {
        var invoice = await db.Set<M10Invoice>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.InvoiceId == invoiceId, ct);
        if (invoice is null) return null;

        var lines = await db.Set<M10InvoiceLine>().AsNoTracking()
            .Where(x => x.InvoiceId == invoiceId).ToListAsync(ct);
        var charges = await db.Set<M10InvoiceCharge>().AsNoTracking()
            .Where(x => x.InvoiceId == invoiceId).ToListAsync(ct);
        var challans = await db.Set<M10InvoiceChallan>().AsNoTracking()
            .Where(x => x.InvoiceId == invoiceId).Join(
                db.Set<M09DeliveryChallan>().AsNoTracking(),
                link => new { link.TenantId, link.ChallanId },
                challan => new { challan.TenantId, challan.ChallanId },
                (link, challan) => new
                {
                    challan.ChallanId, challan.Number, link.Quantity, challan.Status,
                    link.ReleasedAt
                })
            .ToListAsync(ct);
        var events = await db.Set<M10InvoiceEvent>().AsNoTracking()
            .Where(x => x.InvoiceId == invoiceId).OrderBy(x => x.OccurredAt)
            .Select(x => new { x.EventType, x.DetailJson, x.OccurredAt }).ToListAsync(ct);
        return new InvoiceDetailReadModel(invoice.BranchId, new { invoice, lines, charges, challans, events });
    }

    public async Task<object> GetSettingsAsync(CancellationToken ct)
    {
        var tenant = await db.Set<Tenant>().AsNoTracking().SingleAsync(ct);
        var setup = TenantSetupJson.Decode(tenant);
        var chargeTypes = await db.Set<M03ChargeType>().AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new
            {
                x.ChargeTypeId, x.Code, x.Name, x.HsnCode, x.DefaultTaxRatePercent
            }).ToListAsync(ct);
        return new
        {
            version = tenant.Version,
            tcsEnabled = setup.M10TcsEnabled,
            tcsAnnualThreshold = setup.M10TcsAnnualThreshold,
            tcsRatePercent = setup.M10TcsRatePercent,
            eInvoiceCancellationWindowHours = setup.M10EInvoiceCancellationWindowHours,
            chargeTypes
        };
    }

    private static IQueryable<M09DeliveryChallan> ApplyBranchScope(
        IQueryable<M09DeliveryChallan> query, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
    {
        if (scopes.Any(x => x.ScopeType == "All")) return query;
        var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
            .Select(x => x.ScopeId!.Value).ToArray();
        return query.Where(x => branches.Contains(x.BranchId));
    }

    private static IQueryable<M10Invoice> ApplyBranchScope(
        IQueryable<M10Invoice> query, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
    {
        if (scopes.Any(x => x.ScopeType == "All")) return query;
        var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
            .Select(x => x.ScopeId!.Value).ToArray();
        return query.Where(x => branches.Contains(x.BranchId));
    }

    // ── BR-M10-12: Pro-forma preview (non-posting) ───────────────────────────
    public async Task<object> GetProformaPreviewAsync(
        Guid[] challanIds, Guid? branchId,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var challans = await db.Set<M09DeliveryChallan>().AsNoTracking()
            .Where(x => challanIds.Contains(x.ChallanId))
            .Join(db.Set<M03Party>().AsNoTracking(),
                c => c.CustomerPartyId, p => p.PartyId,
                (c, p) => new { c, p })
            .ToListAsync(ct);

        if (challans.Count == 0)
            return new { Lines = Array.Empty<object>(), Note = "No eligible challans found." };

        var lines = challans.Select(x => new
        {
            ChallanId = x.c.ChallanId,
            ChallanNumber = x.c.Number,
            Description = x.c.ProductNameSnapshot,
            Quantity = x.c.DeliveredQuantity,
            TaxableAmount = x.c.DeliveredValueSnapshot,
            GstPercent = 18m, // default — actual rate resolved at posting time
            GstAmount = Math.Round(x.c.DeliveredValueSnapshot * 0.18m, 2),
            Total = Math.Round(x.c.DeliveredValueSnapshot * 1.18m, 2)
        }).ToArray();

        return new
        {
            CustomerName = challans[0].p.TradeName ?? challans[0].p.LegalName,
            Lines = lines,
            Subtotal = lines.Sum(l => l.TaxableAmount),
            TotalGst = lines.Sum(l => l.GstAmount),
            GrandTotal = lines.Sum(l => l.Total),
            Note = "Pro-forma — Not a tax invoice. Amounts are estimates only."
        };
    }

    // ── US-M10-06: Bulk invoice candidates ──────────────────────────────────
    public async Task<object> GetBulkInvoiceCandidatesAsync(
        Guid branchId, DateOnly invoiceDate,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var eligible = await db.Set<M09DeliveryChallan>().AsNoTracking()
            .Where(x => x.BranchId == branchId
                && x.Status == "Delivered" && x.EvidenceState == "Verified"
                && x.ReceiverVerifiedAt != null && x.InvoiceId == null
                && !db.Set<M10InvoiceChallan>().Any(link => link.ChallanId == x.ChallanId && link.ReleasedAt == null))
            .Join(db.Set<M03Party>().AsNoTracking(),
                c => c.CustomerPartyId, p => p.PartyId,
                (c, p) => new { c, CustomerName = p.TradeName ?? p.LegalName })
            .ToListAsync(ct);

        var groups = eligible
            .GroupBy(x => new { x.c.CustomerPartyId, x.c.SiteId })
            .Select(g => new
            {
                CustomerId = g.Key.CustomerPartyId,
                g.First().CustomerName,
                SiteId = g.Key.SiteId,
                ChallanCount = g.Count(),
                EstimatedTaxableAmount = g.Sum(x => x.c.DeliveredValueSnapshot),
                ChallanIds = g.Select(x => x.c.ChallanId).ToArray()
            })
            .ToArray();

        return new { BranchId = branchId, InvoiceDate = invoiceDate, Groups = groups };
    }
}
