namespace Berynx.Application.Delivery;

public sealed record M08PourWrite(
    Guid ScheduleId, Guid? PlantId, DateTimeOffset WindowStart, DateTimeOffset WindowEnd,
    string? Slump, string PlacementMethod, string? PumpType, decimal PumpQuantity,
    string? CustomerEngineer, string? Coordinator, string? SpecialInstructions);

public sealed record M08TripPlanLine(
    Guid? VehicleId, Guid? DriverId, decimal PlannedQuantity,
    string? LotOrHeatNumber, string? MtcReference, SupplierTransportWrite? SupplierTransport = null);

public sealed record SupplierTransportWrite(Guid PurchaseOrderLineId, string CarrierReference);

public interface ISupplierTransportOptions
{
    Task<Berynx.Application.Common.ApplicationResult> ListSupplierTransportOptions(Guid actorId, Guid pourId, CancellationToken ct);
}

public sealed record M08TripPlanWrite(long Version, M08TripPlanLine[] Trips);

public sealed record M08TripActionWrite(
    string ActionId, long Version, string Action, DateTimeOffset DeviceAt,
    decimal? LoadedQuantity, decimal? DeliveredQuantity, decimal? ReturnedQuantity,
    string? BatchSlipNumber, string? ReceiverName, string? ReceiverMobile,
    string? SignatureReference, string? PhotoReference,
    string? ExceptionType, string? ExceptionReason);

public sealed record M08EvidenceResubmissionWrite(
    long Version, string ReceiverName, string? ReceiverMobile,
    string? SignatureReference, string? PhotoReference, string Reason);

public sealed record M08EvidenceReviewWrite(long Version, string Decision, string Reason);
