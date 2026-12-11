using Berynx.Application.Common;

namespace Berynx.Application.SalesOrders;

public interface ISalesOrderWriteStore
{
    Task<ApplicationResult> UpdateDeliveryTolerancesAsync(
        Guid actorUserId, Guid tenantId, string actorSubject, M06ToleranceWrite request, CancellationToken ct);

    Task<ApplicationResult> CreateDirectOrderAsync(
        Guid actorUserId, Guid tenantId, M06DirectOrderWrite request, CancellationToken ct);

    Task<ApplicationResult> CreateFromQuotationAsync(
        Guid actorUserId, Guid tenantId, string actorSubject, Guid quotationId, M06QuoteOrderWrite request, CancellationToken ct);

    Task<ApplicationResult> ConfirmOrderAsync(
        Guid actorUserId, Guid tenantId, Guid orderId, M06ConfirmWrite request, CancellationToken ct);

    Task<ApplicationResult> AddSchedulesAsync(
        Guid actorUserId, Guid tenantId, Guid orderId, M06ScheduleWrite request, CancellationToken ct);

    Task<ApplicationResult> ApplyScheduleAsync(
        Guid actorUserId, Guid tenantId, Guid orderId, Guid scheduleId, M06ApplyAmendmentWrite request, CancellationToken ct);

    Task<ApplicationResult> HoldOrderAsync(
        Guid actorUserId, Guid tenantId, Guid orderId, M06StatusWrite request, CancellationToken ct);

    Task<ApplicationResult> CancelOrderAsync(
        Guid actorUserId, Guid tenantId, Guid orderId, M06StatusWrite request, CancellationToken ct);

    Task<ApplicationResult> ShortCloseOrderAsync(
        Guid actorUserId, Guid tenantId, Guid orderId, M06StatusWrite request, CancellationToken ct);

    Task<ApplicationResult> ReverseShortCloseAsync(
        Guid actorUserId, Guid tenantId, Guid orderId, M06StatusWrite request, CancellationToken ct);

    Task<ApplicationResult> ProposeAmendmentAsync(
        Guid actorUserId, Guid tenantId, Guid orderId, M06AmendmentWrite request, CancellationToken ct);

    Task<ApplicationResult> ApplyAmendmentAsync(
        Guid actorUserId, Guid tenantId, Guid orderId, Guid amendmentId, M06ApplyAmendmentWrite request, CancellationToken ct);
}
