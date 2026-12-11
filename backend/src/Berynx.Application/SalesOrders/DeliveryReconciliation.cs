namespace Berynx.Application.SalesOrders;

public sealed record DeliveryReconciliation(
    IReadOnlyList<DeliveryReconciliationLine> Lines,
    IReadOnlyList<DeliveryReconciliationTrip> Trips,
    bool HasMoreTrips);

public sealed record DeliveryReconciliationLine(
    Guid LineId, string Product, string Unit, decimal Ordered, decimal? Planned,
    decimal? Loaded, decimal? Dispatched, decimal? Arrived, decimal? ReportedDelivered,
    decimal? VerifiedAccepted, decimal? Returned, decimal? Challaned, decimal? Invoiced,
    decimal? NotDispatched, decimal? DispatchedNotAccepted, decimal? AboveOrdered);

public sealed record DeliveryReconciliationTrip(
    Guid TripId, Guid PourId, string Number, string Status, string Unit,
    decimal? Loaded, DateTimeOffset? DispatchedAt, DateTimeOffset? ArrivedAt,
    DateTimeOffset? CompletedAt, decimal? ReportedDelivered, decimal? Returned,
    decimal? VerifiedAccepted, string? EvidenceState, DateTimeOffset? VerifiedAt,
    string? ExceptionType, Guid? ExceptionRecordedBy, DateTimeOffset? ExceptionRecordedAt,
    string? ExceptionReason,
    IReadOnlyList<DeliveryReconciliationEvidence> Evidence);

public sealed record DeliveryReconciliationEvidence(Guid DocumentId, string Purpose);

public static class DeliveryReconciliationQuantities
{
    public static decimal? NotDispatched(decimal ordered, decimal? dispatched) =>
        dispatched is { } quantity ? Math.Max(0m, ordered - quantity) : null;

    public static decimal? DispatchedNotAccepted(decimal? dispatched, decimal? accepted) =>
        dispatched.HasValue && accepted.HasValue ? Math.Max(0m, dispatched.Value - accepted.Value) : null;

    public static decimal? AboveOrdered(decimal ordered, decimal? dispatched) =>
        dispatched is { } quantity ? Math.Max(0m, quantity - ordered) : null;
}
