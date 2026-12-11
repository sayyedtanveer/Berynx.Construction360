using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Quality;

public sealed class M19Dispute : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid DisputeId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public Guid BranchId { get; set; }
    public Guid? CustomerPartyId { get; set; }
    public Guid? SupplierPartyId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid? SalesOrderId { get; set; }
    public Guid? TripId { get; set; }
    public Guid? ChallanId { get; set; }
    public Guid? SampleId { get; set; }
    public string Type { get; set; } = "Other";
    public string Description { get; set; } = "";
    public Guid OwnerUserId { get; set; }
    public string Status { get; set; } = "Open";
    public string Resolution { get; set; } = "";
    public DateTimeOffset OpenedAt { get; set; }
    public Guid OpenedByUserId { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public Guid? ResolvedByUserId { get; set; }
    // Financial resolution linkage (BR-M19-dispute-financial)
    public decimal? ClaimedAmount { get; set; }
    public decimal? SettledAmount { get; set; }
    public string? ResolutionNotes { get; set; }
    public Guid? CreditNoteId { get; set; }
    public Guid? ReplacementChallanId { get; set; }
    public long Version { get; set; } = 1;
}
