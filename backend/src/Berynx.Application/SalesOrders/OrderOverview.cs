namespace Berynx.Application.SalesOrders;

public sealed record OrderOverview(
    IReadOnlyList<OrderOverviewSection> Sections,
    IReadOnlyList<OrderOverviewQuantity> Quantities,
    decimal? EstimatedMarginPercent,
    DeliveryReconciliation? Delivery,
    OrderCostOverview? Costs = null);

public sealed record OrderCostOverview(decimal? ConfirmedSalesNetOfGst, decimal? EstimatedMaterialCost,
    decimal? CommittedMaterialCost, decimal? PostedMaterialCost, decimal? PostedSalesLineRevenue,
    IReadOnlyList<OrderCostSource> Sources, bool HasMoreSources, string ContributionState,
    decimal? PostedAttributedTripExpense, int? ExcludedExpenseMatches, decimal? PurchaseVarianceAlertPercent,
    decimal? CommittedPurchaseChargesExcludingGst = null);

public sealed record OrderCostSource(Guid Id, string Kind, Guid? ParentId, string Number, DateTimeOffset At,
    Guid? OwnerId, Guid? OrderLineId, decimal Quantity, string Unit, decimal Amount,
    decimal? ExpectedPriceVariance, bool PurchaseVarianceAlert, decimal? CommittedPriceVariance = null);

public sealed record OrderOverviewSection(
    string Kind, string State, IReadOnlyList<OrderOverviewRecord> Records, bool HasMore = false);

public sealed record OrderOverviewRecord(
    Guid Id, string Label, string Status, DateTimeOffset At, Guid? ParentId = null);

public sealed record OrderOverviewQuantity(
    Guid LineId, string Product, string Unit, decimal Ordered,
    decimal? Accepted, decimal? EligibleToInvoice, decimal? PostedInvoiceQuantity);

public interface IOrderOverviewReadStore
{
    Task<OrderOverview?> ReadAsync(Guid orderId, Guid userId, bool includeDelivery, CancellationToken ct);
}

public sealed class OrderOverviewOptions
{
    public Guid[] TenantIds { get; set; } = [];
    public Guid[] DeliveryReconciliationTenantIds { get; set; } = [];
}
