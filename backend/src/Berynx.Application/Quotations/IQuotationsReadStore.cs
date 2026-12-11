using Berynx.Application.Common;

namespace Berynx.Application.Quotations;

public interface IQuotationsReadStore
{
    Task<object> ListQuotations(
        Guid userId, string? q, string? status, Guid? customerId, Guid? ownerId, Guid? branchId,
        int page, int pageSize, CancellationToken ct);
    Task<ApplicationResult> GetQuotationDetail(Guid userId, Guid quotationId, CancellationToken ct);
    Task<object> GetCustomerHistory(Guid userId, Guid customerId, int page, int pageSize, CancellationToken ct);
    Task<ApplicationResult> GetPrintHtml(Guid userId, Guid quotationId, CancellationToken ct);
    Task<ApplicationResult> GetPublicQuotation(string token, CancellationToken ct);
}
