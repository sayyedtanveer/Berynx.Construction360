using Berynx.Domain.Delivery;
using Berynx.Domain.DeliveryChallans;
using Berynx.Domain.Invoicing;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Invoicing;

public static class BillableChallansQuery
{
    public static IQueryable<M09DeliveryChallan> Verified(BerynxDbContext db) =>
        db.Set<M09DeliveryChallan>().AsNoTracking()
            .Where(x => x.EvidenceState == "Verified" && x.ReceiverVerifiedAt != null &&
                (x.SignatureReference != null && x.SignatureReference != "" ||
                 x.PhotoReference != null && x.PhotoReference != "") &&
                x.ReceiverName != null && x.ReceiverName != "" &&
                db.Set<M08Trip>().Any(t => t.TenantId == x.TenantId && t.TripId == x.TripId &&
                    t.BranchId == x.BranchId && t.Status == "Completed" &&
                    t.EvidenceState == "Verified" && t.ReceiverVerifiedAt != null &&
                    t.ReceiverVerifiedByUserId != null && t.ReceiverName == x.ReceiverName &&
                    t.SignatureReference == x.SignatureReference && t.PhotoReference == x.PhotoReference &&
                    t.ReceiverVerifiedAt == x.ReceiverVerifiedAt &&
                    (t.SignatureReference != null && t.SignatureReference != "" ||
                     t.PhotoReference != null && t.PhotoReference != "")));

    public static IQueryable<M09DeliveryChallan> Eligible(BerynxDbContext db) =>
        Verified(db).Where(x => x.Status == "Delivered" && x.InvoiceId == null &&
            !db.Set<M10InvoiceChallan>().Any(link => link.TenantId == x.TenantId &&
                link.ChallanId == x.ChallanId && link.ReleasedAt == null));
}
