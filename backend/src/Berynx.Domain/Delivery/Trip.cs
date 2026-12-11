using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Delivery;

public sealed class M08Trip : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid TripId { get; set; }
    public Guid PourId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? PlantId { get; set; }
    public Guid? VehicleId { get; set; }
    public Guid? DriverId { get; set; }
    public Guid? SupplierPurchaseOrderLineId { get; set; }
    public string? SupplierCarrierReference { get; set; }
    public string Number { get; set; } = "";
    public string Status { get; set; } = "Planned";
    public decimal PlannedQuantity { get; set; }
    public decimal LoadedQuantity { get; set; }
    public decimal DeliveredQuantity { get; set; }
    public decimal ReturnedQuantity { get; set; }
    public string? BatchSlipNumber { get; set; }
    public string? LotOrHeatNumber { get; set; }
    public string? MtcReference { get; set; }
    public string? WeighbridgeSlipNumber { get; set; }
    public decimal? GrossWeight { get; set; }
    public decimal? TareWeight { get; set; }
    public decimal? NetWeight { get; set; }
    public DateTimeOffset? LoadedAt { get; set; }
    public DateTimeOffset? DispatchedAt { get; set; }
    public DateTimeOffset? ArrivedAt { get; set; }
    public DateTimeOffset? UnloadingStartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? ReceiverName { get; set; }
    public string? ReceiverMobile { get; set; }
    public string? SignatureReference { get; set; }
    public string? PhotoReference { get; set; }
    public DateTimeOffset? ReceiverVerifiedAt { get; set; }
    public Guid? ReceiverVerifiedByUserId { get; set; }
    public string? EvidenceDecisionReason { get; set; }
    public string EvidenceState { get; set; } = "Missing";
    public string ExceptionType { get; set; } = "";
    public string? ExceptionReason { get; set; }
    public decimal WaitingMinutes { get; set; }
    public decimal WaitingCharge { get; set; }
    public decimal PartLoadCharge { get; set; }
    public decimal? PurchaseRateSnapshot { get; set; }
    public decimal? PurchaseCostSnapshot { get; set; }
    public string CostSnapshotJson { get; set; } = "{}";
    public string? ReplacedByTripId { get; set; }
    public string IdempotencyKey { get; set; } = "";
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public long Version { get; set; } = 1;
}
