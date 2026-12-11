using Berynx.Application.Common;
using Berynx.Domain.Procurement;

namespace Berynx.Application.Procurement;

public sealed record SupplierPaymentAllocationWrite(Guid SupplierInvoiceId, decimal Amount);
public sealed record SupplierPaymentWrite(Guid SubmissionId, Guid SupplierPartyId, Guid BranchId,
    DateOnly PaymentDate, string PaymentMode, string Reference, decimal GrossAmount, decimal ExpectedNetAmount, bool ConfirmedPaid,
    SupplierPaymentAllocationWrite[] Allocations);
public sealed record SupplierAdvanceApply(Guid SubmissionId, long Version, Guid SupplierInvoiceId,
    decimal Amount, DateOnly ApplicationDate);
public sealed record SupplierPaymentReverse(long Version, DateOnly ReversalDate, string Reason);
public sealed record SupplierWithholdingRuleWrite(long Version, SupplierWithholdingRule Rule);
public sealed record SupplierPaymentPreview(Guid SupplierPartyId, Guid BranchId, DateOnly PaymentDate, decimal GrossAmount);

public interface IM07SupplierPayments
{
    public const string ViewPermission = "m07.supplier_payments.view";
    public const string PostPermission = "m07.supplier_payments.post";
    public const string ReversePermission = "m07.supplier_payments.reverse";
    public const string ConfigurePermission = "m07.supplier_payments.configure";

    Task<ApplicationResult> List(Guid actorId, Guid? branchId, Guid? supplierId, int page, CancellationToken ct);
    Task<ApplicationResult> Options(Guid actorId, CancellationToken ct);
    Task<ApplicationResult> PostPayment(Guid actorId, Guid tenantId, SupplierPaymentWrite request, CancellationToken ct);
    Task<ApplicationResult> PreviewPayment(Guid actorId, SupplierPaymentPreview request, CancellationToken ct);
    Task<ApplicationResult> ApplyAdvance(Guid actorId, Guid tenantId, Guid paymentId, SupplierAdvanceApply request, CancellationToken ct);
    Task<ApplicationResult> ReversePayment(Guid actorId, Guid tenantId, Guid paymentId, SupplierPaymentReverse request, CancellationToken ct);
    Task<ApplicationResult> WithholdingRules(CancellationToken ct);
    Task<ApplicationResult> AddWithholdingRule(Guid actorId, Guid tenantId, SupplierWithholdingRuleWrite request, CancellationToken ct);
}
