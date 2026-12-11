using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Berynx.Application.Accounting;
using Berynx.Application.Common;
using Berynx.Application.Procurement;
using Berynx.Domain.Accounting;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Procurement;
using Berynx.Domain.Procurement.Policies;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Berynx.Infrastructure.Procurement;

public sealed partial class EfProcurementWriteStore
{
    private const string PaymentEntity = "SupplierPayment";

    public async Task<ApplicationResult> Options(Guid actorId, CancellationToken ct)
    {
        var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
        var branches = new List<object>();
        foreach (var branch in setup.Branches)
            if (await CanSettle(actorId, IM07SupplierPayments.PostPermission, branch.Id, actorId, ct))
                branches.Add(new { branch.Id, branch.Name });

        var suppliers = branches.Count == 0 ? [] : await (from party in db.Set<M03Party>().AsNoTracking()
            where party.IsActive && db.Set<M03PartyRole>().Any(role => role.TenantId == party.TenantId &&
                role.PartyId == party.PartyId && role.RoleCode == "Supplier")
            orderby party.LegalName, party.PartyId
            select new SupplierOption(party.PartyId, party.TradeName ?? party.LegalName)).ToArrayAsync(ct);
        return ApplicationResult.Ok(new { branches, suppliers });
    }

    public async Task<ApplicationResult> List(Guid actorId, Guid? branchId, Guid? supplierId, int page, CancellationToken ct)
    {
        var scopes = await access.Scopes(actorId, IM07SupplierPayments.ViewPermission, ct);
        var costs = await access.Scopes(actorId, "global.view_cost", ct);
        var items = PaymentScope(db.Set<M07SupplierPayment>().AsNoTracking(), actorId, scopes);
        items = PaymentScope(items, actorId, costs).Where(x => x.BranchId != null && x.SubmissionFingerprint != null);
        if (branchId.HasValue) items = items.Where(x => x.BranchId == branchId);
        if (supplierId.HasValue) items = items.Where(x => x.SupplierPartyId == supplierId);
        const int pageSize = 25;
        var total = await items.CountAsync(ct);
        page = Math.Clamp(page, 1, total == 0 ? 1 : (total - 1) / pageSize + 1);
        var rows = await (from payment in items
                          join supplier in db.Set<M03Party>().AsNoTracking()
                              on new { payment.TenantId, Id = payment.SupplierPartyId }
                              equals new { supplier.TenantId, Id = supplier.PartyId }
                          orderby payment.PaymentDate descending, payment.Number descending, payment.SupplierPaymentId
                          select new
                          {
                              payment.SupplierPaymentId, payment.SupplierPartyId, SupplierName = supplier.TradeName ?? supplier.LegalName,
                              payment.BranchId, payment.Number, payment.PaymentDate, payment.PaymentMode, payment.ReferenceNumber,
                              payment.GrossAmount, payment.TdsAmount, payment.NetBankAmount, payment.Status, payment.Version,
                              payment.JournalId, payment.ReversalJournalId,
                              AppliedAmount = db.Set<M07SupplierPaymentAllocation>().Where(x => x.TenantId == payment.TenantId &&
                                  x.SupplierPaymentId == payment.SupplierPaymentId && x.SupplierInvoiceId != null).Sum(x => x.Amount)
                          }).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var result = rows.Select(row => new
        {
            row.SupplierPaymentId, row.SupplierPartyId, row.SupplierName, row.BranchId, row.Number, row.PaymentDate,
            row.PaymentMode, row.ReferenceNumber, row.GrossAmount, row.TdsAmount, row.NetBankAmount, row.Status,
            row.Version, row.JournalId, row.ReversalJournalId, row.AppliedAmount,
            UnallocatedAdvance = row.Status == "Posted" ? row.GrossAmount - row.AppliedAmount : 0
        });
        return ApplicationResult.Ok(new { rows = result, total, page, pageSize });
    }

    public async Task<ApplicationResult> PostPayment(Guid actorId, Guid tenantId, SupplierPaymentWrite request, CancellationToken ct)
    {
        var reference = request.Reference?.Trim() ?? "";
        if (request.SubmissionId == Guid.Empty || request.SupplierPartyId == Guid.Empty || request.BranchId == Guid.Empty ||
            request.PaymentDate == default || request.PaymentDate > SettlementToday() || request.PaymentMode is not ("Bank" or "Cash") ||
            !request.ConfirmedPaid || reference.Length is < 1 or > 100 || reference.Any(char.IsControl) ||
            !ValidAmount(request.GrossAmount) || request.GrossAmount == 0 || !ValidAmount(request.ExpectedNetAmount) ||
            request.ExpectedNetAmount == 0 || request.Allocations is null or { Length: > 100 } ||
            request.Allocations.Any(x => x is null || x.SupplierInvoiceId == Guid.Empty || !ValidAmount(x.Amount) || x.Amount == 0) ||
            request.Allocations.Select(x => x.SupplierInvoiceId).Distinct().Count() != request.Allocations.Length ||
            request.Allocations.Sum(x => x.Amount) > request.GrossAmount)
            throw new ValidationException("Enter a verified bank or cash payment with a reference, branch, date, and valid bill amounts within the gross payment.");
        if (!await CanSettle(actorId, IM07SupplierPayments.PostPermission, request.BranchId, actorId, ct))
            return ApplicationResult.Forbid();

        var referenceKey = reference.ToUpperInvariant();
        var fingerprint = SettlementFingerprint(new { request.SupplierPartyId, request.BranchId, request.PaymentDate,
            request.PaymentMode, referenceKey, GrossAmount = Normalize(request.GrossAmount), NetAmount = Normalize(request.ExpectedNetAmount),
            Allocations = request.Allocations.OrderBy(x => x.SupplierInvoiceId).Select(x => new { x.SupplierInvoiceId, Amount = Normalize(x.Amount) }) });
        return await SettlementTransaction(async () =>
        {
            var existing = await db.Set<M07SupplierPayment>().SingleOrDefaultAsync(x => x.SupplierPaymentId == request.SubmissionId, ct);
            if (existing is not null)
            {
                if (existing.BranchId != request.BranchId || existing.SubmissionFingerprint != fingerprint ||
                    !await CanSettle(actorId, IM07SupplierPayments.PostPermission, request.BranchId, existing.RecordedByUserId, ct))
                    return SettlementConflict("This payment submission is already in use. Refresh the supplier payments before retrying.");
                return PaymentResult(existing, true);
            }
            if (await db.Set<M07SupplierPayment>().AnyAsync(x => x.Status == "Posted" && x.BranchId == request.BranchId &&
                x.PaymentMode == request.PaymentMode && x.ReferenceKey == referenceKey, ct))
                return SettlementConflict("This payment reference is already posted for the branch and payment mode.");
            if (await SettlementPeriodLocked(request.PaymentDate, ct))
                return SettlementConflict("The payment date is in a locked accounting period.");

            var supplier = await db.Set<M03Party>().SingleOrDefaultAsync(x => x.PartyId == request.SupplierPartyId && x.IsActive &&
                db.Set<M03PartyRole>().Any(role => role.TenantId == x.TenantId && role.PartyId == x.PartyId && role.RoleCode == "Supplier"), ct)
                ?? throw new ValidationException("Choose an active supplier.");
            var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
            var branch = setup.Branches.SingleOrDefault(x => x.Id == request.BranchId)
                ?? throw new ValidationException("Choose a configured branch.");
            var rule = EffectiveWithholdingRule(setup, supplier.TdsCategory, request.PaymentDate);
            if (rule is null)
                return SettlementConflict("The supplier needs one effective accountant-authorized withholding rule, including for a zero-withholding payment.");
            var tds = SupplierSettlementPolicy.CalculateWithholding(rule, request.GrossAmount);
            if (request.ExpectedNetAmount != request.GrossAmount - tds)
                return SettlementConflict("The net amount does not match the effective withholding rule. Refresh the preview and verify the recorded payment.");
            var fundingCode = request.PaymentMode == "Bank" ? M12MappingCodes.ReceiptBank : M12MappingCodes.ReceiptCash;
            var requiredCodes = tds > 0 ? new[] { M12MappingCodes.Payables, fundingCode, M12MappingCodes.TdsPayable }
                : [M12MappingCodes.Payables, fundingCode];
            IReadOnlyDictionary<string, string> mappings;
            try { mappings = await LedgerMappingResolver.Resolve(db, setup, request.BranchId, branch.Gstin,
                request.PaymentDate, requiredCodes, ct); }
            catch (InvalidOperationException error) { throw new ValidationException(error.Message); }
            if (mappings.Values.Distinct(StringComparer.OrdinalIgnoreCase).Count() != mappings.Count)
                return SettlementConflict("Payables, cash or bank, and withholding must use distinct accounts.");
            var invoices = await SettlementInvoices(actorId, supplier.PartyId, request.BranchId, request.PaymentDate,
                mappings[M12MappingCodes.Payables], request.Allocations, ct);
            if (invoices is null) return SettlementConflict("At least one bill is unavailable, outside scope, or above its open balance.");

            var payment = new M07SupplierPayment
            {
                TenantId = tenantId, SupplierPaymentId = request.SubmissionId, SupplierPartyId = supplier.PartyId,
                BranchId = branch.Id, RecordedByUserId = actorId, PaymentDate = request.PaymentDate,
                PaymentMode = request.PaymentMode, ReferenceNumber = reference, ReferenceKey = referenceKey,
                GrossAmount = request.GrossAmount, TdsAmount = tds, NetBankAmount = request.GrossAmount - tds,
                Status = "Posted", CreatedAt = DateTimeOffset.UtcNow, PostedAt = DateTimeOffset.UtcNow,
                SubmissionFingerprint = fingerprint, WithholdingSnapshotJson = JsonSerializer.Serialize(rule, Json)
            };
            var narration = $"Supplier payment {reference}";
            var lines = new List<M12LineDraft>
            {
                new(mappings[M12MappingCodes.Payables], supplier.PartyId, branch.Id, null, null, null, narration, payment.GrossAmount, 0),
                new(mappings[fundingCode], null, branch.Id, null, null, null, narration, 0, payment.NetBankAmount)
            };
            if (tds > 0)
                lines.Add(new(mappings[M12MappingCodes.TdsPayable], null, branch.Id, null, null, null, narration, 0, tds));
            var voucher = await posting.PostAsync(new M12PostCommand(tenantId, actorId, branch.Id, request.PaymentDate,
                "Payment", "M07", payment.SupplierPaymentId, $"M07:{payment.SupplierPaymentId}:supplier-payment",
                narration, lines, false), ct);
            payment.Number = voucher.Number;
            payment.JournalId = voucher.VoucherId;
            db.Add(payment);
            AllocatePayment(payment, invoices, request.Allocations);
            db.Add(Activity(tenantId, actorId, PaymentEntity, payment.SupplierPaymentId, "Posted",
                new { payment.JournalId, payment.GrossAmount, payment.TdsAmount, payment.NetBankAmount, request.Allocations }, DateTimeOffset.UtcNow));
            return PaymentResult(payment);
        }, ct);
    }

    public async Task<ApplicationResult> PreviewPayment(Guid actorId, SupplierPaymentPreview request, CancellationToken ct)
    {
        if (!ValidAmount(request.GrossAmount) || request.GrossAmount <= 0 || request.PaymentDate == default ||
            request.PaymentDate > SettlementToday()) throw new ValidationException("Enter a valid payment date and gross amount.");
        if (!await CanSettle(actorId, IM07SupplierPayments.PostPermission, request.BranchId, actorId, ct)) return ApplicationResult.Forbid();
        var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
        if (!setup.Branches.Any(x => x.Id == request.BranchId)) return ApplicationResult.NotFound();
        var supplier = await db.Set<M03Party>().AsNoTracking().SingleOrDefaultAsync(x => x.PartyId == request.SupplierPartyId && x.IsActive &&
            db.Set<M03PartyRole>().Any(role => role.TenantId == x.TenantId && role.PartyId == x.PartyId && role.RoleCode == "Supplier"), ct);
        if (supplier is null) return ApplicationResult.NotFound();
        var rule = EffectiveWithholdingRule(setup, supplier.TdsCategory, request.PaymentDate);
        if (rule is null) return SettlementConflict("The supplier needs one effective accountant-authorized withholding rule.");
        var tds = SupplierSettlementPolicy.CalculateWithholding(rule, request.GrossAmount);
        return ApplicationResult.Ok(new { request.GrossAmount, TdsAmount = tds, NetBankAmount = request.GrossAmount - tds,
            rule.Category, rule.AuthorizationReference });
    }

    public async Task<ApplicationResult> ApplyAdvance(Guid actorId, Guid tenantId, Guid paymentId, SupplierAdvanceApply request, CancellationToken ct)
    {
        if (request.SubmissionId == Guid.Empty || request.SupplierInvoiceId == Guid.Empty || request.ApplicationDate == default ||
            request.ApplicationDate > SettlementToday() || !ValidAmount(request.Amount) || request.Amount == 0)
            throw new ValidationException("Enter an open bill, valid application date and positive advance amount.");
        var fingerprint = SettlementFingerprint(new { paymentId, request.SupplierInvoiceId, request.ApplicationDate,
            Amount = Normalize(request.Amount) });
        return await SettlementTransaction(async () =>
        {
            var payment = await AccessiblePayment(actorId, paymentId, IM07SupplierPayments.PostPermission, ct);
            if (payment?.BranchId is not { } branchId) return ApplicationResult.NotFound();
            var previous = await db.Set<M07Activity>().AsNoTracking().SingleOrDefaultAsync(x => x.ActivityId == request.SubmissionId, ct);
            if (previous is not null)
            {
                using var detail = JsonDocument.Parse(previous.DetailJson);
                return previous.EntityType == PaymentEntity && previous.EntityId == paymentId && previous.Action == "Advance applied" &&
                       detail.RootElement.TryGetProperty("fingerprint", out var stored) && stored.GetString() == fingerprint
                    ? PaymentResult(payment, true) : SettlementConflict("This advance submission is already in use.");
            }
            if (payment.Status != "Posted" || payment.Version != request.Version || request.ApplicationDate < payment.PaymentDate)
                return SettlementConflict("Reload the current posted advance and choose a date on or after the payment.");
            if (await SettlementPeriodLocked(request.ApplicationDate, ct))
                return SettlementConflict("The advance application is in a locked accounting period.");

            var applied = await db.Set<M07SupplierPaymentAllocation>().Where(x => x.SupplierPaymentId == paymentId &&
                x.SupplierInvoiceId != null).SumAsync(x => x.Amount, ct);
            if (request.Amount > payment.GrossAmount - applied) return SettlementConflict("The application exceeds the remaining supplier advance.");
            var source = await OriginalPaymentVoucher(payment, ct);
            var payableCode = source?.Lines.SingleOrDefault(x => x.PartyId == payment.SupplierPartyId && x.Debit == payment.GrossAmount)?.LedgerCode;
            if (payableCode is null) return SettlementConflict("The supplier advance voucher could not be verified.");
            SupplierPaymentAllocationWrite[] allocations = [new(request.SupplierInvoiceId, request.Amount)];
            var invoices = await SettlementInvoices(actorId, payment.SupplierPartyId, branchId, request.ApplicationDate,
                payableCode, allocations, ct);
            if (invoices is null) return SettlementConflict("The bill is unavailable or does not share the advance’s payable account.");
            AllocatePayment(payment, invoices, allocations);
            payment.Version++;
            var audit = Activity(tenantId, actorId, PaymentEntity, paymentId, "Advance applied",
                new { fingerprint, request.SupplierInvoiceId, request.ApplicationDate, request.Amount }, DateTimeOffset.UtcNow);
            audit.ActivityId = request.SubmissionId;
            db.Add(audit);
            return PaymentResult(payment);
        }, ct);
    }

    public async Task<ApplicationResult> ReversePayment(Guid actorId, Guid tenantId, Guid paymentId,
        SupplierPaymentReverse request, CancellationToken ct)
    {
        var reason = request.Reason?.Trim();
        if (request.ReversalDate == default || request.ReversalDate > SettlementToday() || reason is not { Length: > 0 and <= 200 })
            throw new ValidationException("Enter a valid reversal date and a reason of up to 200 characters.");
        return await SettlementTransaction(async () =>
        {
            var payment = await AccessiblePayment(actorId, paymentId, IM07SupplierPayments.ReversePermission, ct);
            if (payment?.BranchId is not { } branchId) return ApplicationResult.NotFound();
            if (payment.Status == "Reversed")
            {
                var expectedNarration = $"Reversal of {payment.Number}: {reason}";
                var same = await db.Set<M12Voucher>().AnyAsync(x => x.VoucherId == payment.ReversalJournalId &&
                    x.VoucherDate == request.ReversalDate && x.Narration == expectedNarration, ct);
                return same ? PaymentResult(payment, true) : SettlementConflict("The payment already has a different reversal.");
            }
            if (payment.Status != "Posted" || payment.Version != request.Version || request.ReversalDate < payment.PaymentDate)
                return SettlementConflict("Reload the current posted payment and use a reversal date on or after the payment.");
            if (await SettlementPeriodLocked(request.ReversalDate, ct))
                return SettlementConflict("The reversal date is in a locked accounting period.");
            var lastApplication = await db.Set<M07Activity>().AsNoTracking().Where(x => x.EntityType == PaymentEntity &&
                x.EntityId == paymentId && x.Action == "Advance applied").Select(x => x.DetailJson).ToListAsync(ct);
            foreach (var json in lastApplication)
            {
                using var detail = JsonDocument.Parse(json);
                if (request.ReversalDate < detail.RootElement.GetProperty("applicationDate").Deserialize<DateOnly>())
                    return SettlementConflict("The reversal date cannot precede an advance application.");
            }
            var source = await OriginalPaymentVoucher(payment, ct);
            if (source is null) return SettlementConflict("The original supplier payment voucher could not be verified.");
            var allocations = await db.Set<M07SupplierPaymentAllocation>().Where(x => x.SupplierPaymentId == paymentId &&
                x.SupplierInvoiceId != null).GroupBy(x => x.SupplierInvoiceId!.Value)
                .Select(x => new SupplierPaymentAllocationWrite(x.Key, x.Sum(y => y.Amount))).ToArrayAsync(ct);
            var payableCode = source.Lines.SingleOrDefault(x => x.PartyId == payment.SupplierPartyId && x.Debit == payment.GrossAmount)?.LedgerCode;
            if (payableCode is null) return SettlementConflict("The original supplier payable line could not be verified.");
            var invoices = await SettlementInvoices(actorId, payment.SupplierPartyId, branchId, request.ReversalDate,
                payableCode, allocations, ct, reversing: true);
            if (invoices is null) return SettlementConflict("The original bill allocations no longer reconcile or are outside scope.");
            var voucher = await posting.PostAsync(new M12PostCommand(tenantId, actorId, branchId, request.ReversalDate,
                source.Voucher.VoucherType, "M07", paymentId, $"M07:{paymentId}:supplier-payment-reversal",
                $"Reversal of {payment.Number}: {reason}", M12Rules.ReversalLines(source.Lines), false, source.Voucher.VoucherId), ct);
            foreach (var allocation in allocations) UpdateBillBalance(invoices[allocation.SupplierInvoiceId], -allocation.Amount);
            payment.ReversalJournalId = voucher.VoucherId;
            payment.Status = "Reversed";
            payment.Version++;
            db.Add(Activity(tenantId, actorId, PaymentEntity, paymentId, "Reversed",
                new { payment.JournalId, payment.ReversalJournalId, request.ReversalDate, reason }, DateTimeOffset.UtcNow));
            return PaymentResult(payment);
        }, ct);
    }

    public async Task<ApplicationResult> WithholdingRules(CancellationToken ct)
    {
        var tenant = await db.Set<Tenant>().AsNoTracking().SingleAsync(ct);
        return ApplicationResult.Ok(new { tenant.Version, Rules = TenantSetupJson.Decode(tenant).M07SupplierWithholdingRules });
    }

    public async Task<ApplicationResult> AddWithholdingRule(Guid actorId, Guid tenantId, SupplierWithholdingRuleWrite request, CancellationToken ct)
    {
        if (request.Rule is not { } input || input.Category?.Trim() is not { Length: > 0 and <= 48 } category ||
            input.AuthorizationReference?.Trim() is not { Length: > 0 and <= 200 } authorization ||
            input.EffectiveFrom == default || input.EffectiveTo < input.EffectiveFrom || !ValidAmount(input.Threshold) ||
            input.RatePercent is < 0 or >= 100 || decimal.Round(input.RatePercent, 4) != input.RatePercent)
            throw new ValidationException("Enter an authorized category, valid effective dates, threshold and rate.");
        var rule = input with { Category = category, AuthorizationReference = authorization };
        if (rule.Basis == "Exempt" ? rule.Threshold != 0 || rule.RatePercent != 0 :
            rule.Basis != "GrossAbovePaymentThreshold" || rule.RatePercent <= 0)
            throw new ValidationException("Choose exemption or the supported per-payment gross threshold basis and its authorized values.");
        return await SettlementTransaction(async () =>
        {
            var tenant = await db.Set<Tenant>().SingleAsync(ct);
            if (tenant.Version != request.Version) return SettlementConflict("The settings changed. Reload and try again.");
            var setup = TenantSetupJson.Decode(tenant);
            if (setup.M07SupplierWithholdingRules.Any(existing => existing.Category.Equals(category, StringComparison.OrdinalIgnoreCase) &&
                M12LedgerMappingRules.Overlaps(existing.EffectiveFrom, existing.EffectiveTo, rule.EffectiveFrom, rule.EffectiveTo)))
                return SettlementConflict("The proposed date range overlaps an approved rule for this category.");
            setup.M07SupplierWithholdingRules.Add(rule);
            tenant.Configuration = OnboardingStore.Encode(setup);
            tenant.Version++;
            db.Add(Activity(tenantId, actorId, "SupplierWithholding", tenantId, "Rule added", rule, DateTimeOffset.UtcNow));
            return ApplicationResult.Ok(new { tenant.Version, Rule = rule });
        }, ct);
    }

    private async Task<Dictionary<Guid, M07SupplierInvoice>?> SettlementInvoices(Guid actorId, Guid supplierId, Guid branchId,
        DateOnly date, string payableLedger, IReadOnlyList<SupplierPaymentAllocationWrite> allocations, CancellationToken ct,
        bool reversing = false)
    {
        var ids = allocations.Select(x => x.SupplierInvoiceId).ToArray();
        if (ids.Length == 0) return [];
        var bills = await (from bill in db.Set<M07SupplierInvoice>()
                           join order in db.Set<M07PurchaseOrder>()
                               on new { bill.TenantId, Id = bill.PurchaseOrderId } equals new { order.TenantId, Id = (Guid?)order.PurchaseOrderId }
                           join voucher in db.Set<M12Voucher>()
                               on new { bill.TenantId, Id = bill.JournalId } equals new { voucher.TenantId, Id = (Guid?)voucher.VoucherId }
                           where ids.Contains(bill.SupplierInvoiceId) && bill.SupplierPartyId == supplierId && order.SupplierPartyId == supplierId &&
                                 order.BranchId == branchId && voucher.BranchId == branchId && bill.InvoiceDate <= date && bill.PostedAt != null &&
                                 (bill.Status == "Posted" || bill.Status == "Part-paid" || bill.Status == "Paid") &&
                                 voucher.SourceModule == "M07" && voucher.VoucherType == "Purchase" && voucher.Status == "Posted" &&
                                 voucher.SourceEntityId == bill.SupplierInvoiceId && voucher.ReversalOfVoucherId == null &&
                                 !db.Set<M12Voucher>().Any(x => x.ReversalOfVoucherId == voucher.VoucherId && x.Status == "Posted") &&
                                 db.Set<M12VoucherLine>().Any(line => line.VoucherId == voucher.VoucherId && line.PartyId == supplierId &&
                                     line.Credit == bill.Total && line.Debit == 0 && line.LedgerCode == payableLedger)
                           select new { Bill = bill, order.CreatedByUserId }).AsTracking().ToListAsync(ct);
        if (bills.Count != ids.Length) return null;
        var byId = bills.ToDictionary(x => x.Bill.SupplierInvoiceId);
        foreach (var allocation in allocations)
        {
            var bill = byId[allocation.SupplierInvoiceId];
            if (allocation.Amount > (reversing ? bill.Bill.PaidAmount : bill.Bill.Total - bill.Bill.PaidAmount) ||
                !await access.CanAccess("M07", actorId, "m07.purchase_orders.view", branchId, null, bill.CreatedByUserId, ct, write: false) ||
                !await access.CanAccess("M07", actorId, "global.view_cost", branchId, null, bill.CreatedByUserId, ct, write: false))
                return null;
        }
        return byId.ToDictionary(x => x.Key, x => x.Value.Bill);
    }

    private void AllocatePayment(M07SupplierPayment payment, Dictionary<Guid, M07SupplierInvoice> invoices,
        IReadOnlyList<SupplierPaymentAllocationWrite> allocations)
    {
        foreach (var allocation in allocations)
        {
            UpdateBillBalance(invoices[allocation.SupplierInvoiceId], allocation.Amount);
            db.Add(new M07SupplierPaymentAllocation { TenantId = payment.TenantId, AllocationId = Guid.NewGuid(),
                SupplierPaymentId = payment.SupplierPaymentId, SupplierInvoiceId = allocation.SupplierInvoiceId, Amount = allocation.Amount });
        }
    }

    private static void UpdateBillBalance(M07SupplierInvoice invoice, decimal delta)
    {
        invoice.PaidAmount += delta;
        invoice.Status = invoice.PaidAmount == 0 ? "Posted" : invoice.PaidAmount == invoice.Total ? "Paid" : "Part-paid";
        invoice.Version++;
    }

    private async Task<M07SupplierPayment?> AccessiblePayment(Guid actorId, Guid paymentId, string permission, CancellationToken ct)
    {
        var payment = await db.Set<M07SupplierPayment>().SingleOrDefaultAsync(x => x.SupplierPaymentId == paymentId &&
            x.BranchId != null && x.SubmissionFingerprint != null, ct);
        return payment?.BranchId is { } branchId && await CanSettle(actorId, permission, branchId, payment.RecordedByUserId, ct)
            ? payment : null;
    }

    private async Task<bool> CanSettle(Guid actorId, string permission, Guid branchId, Guid? ownerId, CancellationToken ct) =>
        await access.CanAccess("M07", actorId, permission, branchId, null, ownerId, ct) &&
        await access.CanAccess("M07", actorId, "global.view_cost", branchId, null, ownerId, ct, write: false);

    private async Task<PaymentVoucher?> OriginalPaymentVoucher(M07SupplierPayment payment, CancellationToken ct)
    {
        var voucher = await db.Set<M12Voucher>().AsNoTracking().SingleOrDefaultAsync(x => x.VoucherId == payment.JournalId &&
            x.BranchId == payment.BranchId && x.SourceModule == "M07" && x.SourceEntityId == payment.SupplierPaymentId &&
            x.VoucherType == "Payment" && x.Status == "Posted" && x.ReversalOfVoucherId == null && x.TotalDebit == payment.GrossAmount, ct);
        if (voucher is null || await db.Set<M12Voucher>().AnyAsync(x => x.ReversalOfVoucherId == voucher.VoucherId, ct)) return null;
        return new PaymentVoucher(voucher, await db.Set<M12VoucherLine>().AsNoTracking()
            .Where(x => x.VoucherId == voucher.VoucherId).OrderBy(x => x.VoucherLineId).ToListAsync(ct));
    }

    private async Task<ApplicationResult> SettlementTransaction(Func<Task<ApplicationResult>> apply, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var result = await apply();
            if (result.Kind != ApplicationResultKind.Ok) return result;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (PostgresException ex) when (IsPostingConflict(ex))
        { return SettlementConflict("The supplier balance or payment reference changed. Refresh and retry the same submission."); }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.InnerException is PostgresException pg && IsPostingConflict(pg))
        { return SettlementConflict("The supplier balance or payment reference changed. Refresh and retry the same submission."); }
    }

    private static IQueryable<M07SupplierPayment> PaymentScope(IQueryable<M07SupplierPayment> rows, Guid actorId,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
    {
        if (scopes.Any(x => x.ScopeType == "All")) return rows;
        var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId.HasValue).Select(x => x.ScopeId!.Value).ToArray();
        var own = scopes.Any(x => x.ScopeType == "Own");
        return rows.Where(x => (own && x.RecordedByUserId == actorId) || (x.BranchId.HasValue && branches.Contains(x.BranchId.Value)));
    }

    private Task<bool> SettlementPeriodLocked(DateOnly date, CancellationToken ct) =>
        db.Set<M12FinancialPeriod>().AnyAsync(x => x.IsLocked && x.PeriodStart <= date && x.PeriodEnd >= date, ct);

    private static DateOnly SettlementToday() => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);
    private static SupplierWithholdingRule? EffectiveWithholdingRule(Setup setup, string? category, DateOnly date)
    {
        var matching = setup.M07SupplierWithholdingRules.Where(rule => !string.IsNullOrWhiteSpace(category) &&
            rule.Category.Equals(category.Trim(), StringComparison.OrdinalIgnoreCase) && rule.EffectiveFrom <= date &&
            (!rule.EffectiveTo.HasValue || rule.EffectiveTo >= date)).Take(2).ToArray();
        return matching.Length == 1 ? matching[0] : null;
    }
    private static string SettlementFingerprint(object snapshot) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(snapshot, Json)));
    private static ApplicationResult SettlementConflict(string detail) => ApplicationResult.Conflict(new { detail });
    private static ApplicationResult PaymentResult(M07SupplierPayment payment, bool duplicate = false) => ApplicationResult.Ok(new
    {
        payment.SupplierPaymentId, payment.Number, payment.Status, payment.GrossAmount, payment.TdsAmount, payment.NetBankAmount,
        payment.JournalId, payment.ReversalJournalId, payment.Version, duplicate
    });

    private sealed record SupplierOption(Guid PartyId, string Name);
    private sealed record PaymentVoucher(M12Voucher Voucher, IReadOnlyList<M12VoucherLine> Lines);
}
