using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Berynx.Application.Accounting;
using Berynx.Application.IdentityAccess;
using Berynx.Domain.IdentityAccess;
using Berynx.Application.Common;
using Berynx.Application.Receivables;
using Berynx.Domain.Accounting;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Receivables;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Berynx.Infrastructure.Receivables;

public sealed class EfReceivablesWriteStore(
    BerynxDbContext db,
    IM12PostingEngine posting, IM02ApprovalEngine approvals) : IReceivablesWriteStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ApplicationResult> CreateReceiptDraftAsync(
        Guid actorUserId, Guid tenantId, M11ReceiptDraftRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var previous = await db.Set<M11Receipt>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, ct);
        if (previous is not null)
        {
            var priorAllocations = await db.Set<M11ReceiptAllocation>().AsNoTracking()
                .Where(x => x.ReceiptId == previous.ReceiptId)
                .Select(x => new { x.InvoiceId, x.Amount }).ToListAsync(ct);
            var requestedAllocations = request.Allocations
                .Select(x => new { x.InvoiceId, x.Amount }).OrderBy(x => x.InvoiceId).ToArray();
            if (previous.CustomerPartyId != request.CustomerPartyId || previous.Amount != request.Amount ||
                previous.TdsAmount != request.TdsAmount || previous.BankCharges != request.BankCharges ||
                previous.BranchId != request.BranchId || previous.ReceiptDate != request.ReceiptDate ||
                previous.PaymentMethod != request.PaymentMethod ||
                !string.Equals(previous.ReferenceNumber, request.ReferenceNumber?.Trim() ?? "", StringComparison.Ordinal) ||
                !string.Equals(previous.Notes, request.Notes?.Trim() ?? "", StringComparison.Ordinal) ||
                !priorAllocations.OrderBy(x => x.InvoiceId).SequenceEqual(requestedAllocations))
                return ApplicationResult.Conflict(new { detail = "Idempotency key was used for another receipt draft." });
            return ApplicationResult.Created($"/api/v1/m11/receipts/{previous.ReceiptId}",
                new { previous.ReceiptId, previous.Status, duplicate = true });
        }

        var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
        if (!setup.Branches.Any(x => x.Id == request.BranchId))
            return ApplicationResult.Conflict(new { detail = "Receipt branch is not configured for this tenant." });
        var customer = await db.Set<M03Party>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.PartyId == request.CustomerPartyId, ct);
        if (customer is null) return ApplicationResult.NotFound(new { detail = "Customer not found." });
        if (!await db.Set<M03PartyRole>().AnyAsync(x =>
                x.PartyId == request.CustomerPartyId && x.RoleCode == "Customer", ct))
            return ApplicationResult.Conflict(new { detail = "Select an active M03 customer." });

        var allocated = M11Rules.ValidateAndGetAdvance(request.Amount, request.Allocations.Select(x => x.Amount));
        var invoices = await db.Set<M10Invoice>().AsNoTracking()
            .Where(x => request.Allocations.Select(a => a.InvoiceId).Contains(x.InvoiceId)).ToDictionaryAsync(x => x.InvoiceId, ct);
        if (invoices.Count != request.Allocations.Select(x => x.InvoiceId).Distinct().Count())
            return ApplicationResult.NotFound(new { detail = "One or more invoices were not found in this tenant." });
        var outstanding = (await EfReceivablesReadStore.ReadOpenInvoices(db, request.CustomerPartyId, request.BranchId, scopes, ct))
            .ToDictionary(x => x.InvoiceId, x => x.Outstanding);
        foreach (var allocation in request.Allocations)
        {
            var invoice = invoices[allocation.InvoiceId];
            if (invoice.CustomerPartyId != request.CustomerPartyId || invoice.BranchId != request.BranchId)
                return ApplicationResult.Conflict(new { detail = "Receipt allocations must match customer and branch." });
            try
            {
                M11Rules.RequirePostedInvoice(invoice.Status, outstanding.GetValueOrDefault(invoice.InvoiceId), allocation.Amount);
            }
            catch (InvalidOperationException ex)
            {
                return ApplicationResult.Conflict(new { detail = ex.Message, invoiceId = invoice.InvoiceId });
            }
        }
        var receipt = new M11Receipt
        {
            TenantId = tenantId,
            ReceiptId = Guid.NewGuid(),
            CustomerPartyId = request.CustomerPartyId,
            BranchId = request.BranchId,
            ReceiptDate = request.ReceiptDate,
            Status = "Draft",
            PaymentMethod = request.PaymentMethod,
            ChequeStatus = request.PaymentMethod == "Post-dated cheque" ? "Held" :
                request.PaymentMethod == "Cheque" ? "Received" : null,
            ReferenceNumber = request.ReferenceNumber?.Trim() ?? "",
            Amount = request.Amount,
            TdsAmount = request.TdsAmount,
            BankCharges = request.BankCharges,
            AllocatedAmount = request.Allocations.Sum(x => x.Amount),
            AdvanceAmount = allocated,
            Notes = request.Notes?.Trim() ?? "",
            IdempotencyKey = request.IdempotencyKey,
            CreatedByUserId = actorUserId,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.Add(receipt);
        foreach (var allocation in request.Allocations)
            db.Add(new M11ReceiptAllocation
            {
                TenantId = tenantId, AllocationId = Guid.NewGuid(),
                ReceiptId = receipt.ReceiptId, InvoiceId = allocation.InvoiceId, Amount = allocation.Amount
            });
        db.Add(new M11ReceivableEvent
        {
            TenantId = tenantId, EventId = Guid.NewGuid(), ReceiptId = receipt.ReceiptId,
            ActorUserId = actorUserId, EventType = "Receipt draft created",
            DetailJson = JsonSerializer.Serialize(new
            {
                receipt.Amount, receipt.AllocatedAmount, receipt.AdvanceAmount,
                request.TdsAmount, request.BankCharges, request.Allocations
            }, Json),
            OccurredAt = DateTimeOffset.UtcNow
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return ApplicationResult.Conflict(new { detail = "Receipt draft was submitted concurrently; reload before retrying." });
        }
        return ApplicationResult.Created($"/api/v1/m11/receipts/{receipt.ReceiptId}", new
        {
            receipt.ReceiptId, receipt.Status, receipt.Amount, receipt.AllocatedAmount,
            receipt.AdvanceAmount
        });
    }

    public async Task<ApplicationResult> PostReceiptAsync(
        Guid actorUserId, Guid tenantId, Guid receiptId, M11ReceiptPostRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var receipt = await db.Set<M11Receipt>().SingleOrDefaultAsync(x => x.ReceiptId == receiptId, ct);
        if (receipt is null) return ApplicationResult.NotFound();
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == receipt.BranchId))
            return ApplicationResult.Forbid();
        if (receipt.Status == "Posted" && receipt.VoucherId is { } voucherId)
            return ApplicationResult.Ok(new { receipt.ReceiptId, receipt.Number, receipt.Status, voucherId, idempotent = true });
        if (receipt.Version != request.Version || receipt.Status != "Draft")
            return ApplicationResult.Conflict(new { detail = "The receipt changed or is no longer a draft." });
        try
        {
            M11Rules.RequirePostableReceipt(receipt.PaymentMethod, receipt.Amount, receipt.TdsAmount,
                receipt.BankCharges, receipt.AllocatedAmount, receipt.AdvanceAmount);
        }
        catch (InvalidOperationException ex)
        {
            return ApplicationResult.Conflict(new { detail = ex.Message });
        }
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        try
        {
            await db.Entry(receipt).ReloadAsync(ct);
            if (receipt.Status == "Posted" && receipt.VoucherId is { } concurrentlyPosted)
                return ApplicationResult.Ok(new { receipt.ReceiptId, receipt.Number, receipt.Status, voucherId = concurrentlyPosted, idempotent = true });
            if (receipt.Version != request.Version || receipt.Status != "Draft")
                return ApplicationResult.Conflict(new { detail = "The receipt changed during posting; reload and retry." });

            var links = await db.Set<M11ReceiptAllocation>().Where(x => x.ReceiptId == receipt.ReceiptId).ToListAsync(ct);
            if (links.Sum(x => x.Amount) != receipt.AllocatedAmount)
                throw new ValidationException("Receipt allocation rows do not match the saved allocated total.");
            var invoiceIds = links.Select(x => x.InvoiceId).Distinct().ToArray();
            var invoices = await db.Set<M10Invoice>().Where(x => invoiceIds.Contains(x.InvoiceId)).ToListAsync(ct);
            if (invoices.Count != invoiceIds.Length)
                throw new ValidationException("A receipt allocation references a missing invoice.");
            var invoicesById = invoices.ToDictionary(x => x.InvoiceId);
            var outstanding = (await EfReceivablesReadStore.ReadOpenInvoices(db, receipt.CustomerPartyId, receipt.BranchId, scopes, ct))
                .ToDictionary(x => x.InvoiceId, x => x.Outstanding);
            foreach (var allocation in links)
            {
                var invoice = invoicesById[allocation.InvoiceId];
                if (invoice.Status != "Posted" || invoice.CustomerPartyId != receipt.CustomerPartyId || invoice.BranchId != receipt.BranchId)
                    throw new ValidationException("Receipt allocations must reference a posted invoice for the same customer and branch.");
                M11Rules.RequirePostedInvoice(invoice.Status, outstanding.GetValueOrDefault(invoice.InvoiceId), allocation.Amount);
            }

            var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
            var branch = setup.Branches.SingleOrDefault(x => x.Id == receipt.BranchId);
            if (branch is null || string.IsNullOrWhiteSpace(branch.Gstin))
                throw new ValidationException("Configure a branch GSTIN before posting the receipt.");
            var cashMap = receipt.PaymentMethod switch
            {
                "Cash" => M12MappingCodes.ReceiptCash,
                "Bank transfer" => M12MappingCodes.ReceiptBank,
                "UPI" => M12MappingCodes.ReceiptUpi,
                _ => throw new ValidationException("Unsupported receipt payment method.")
            };
            var required = new List<string>();
            if (receipt.Amount - receipt.TdsAmount - receipt.BankCharges > 0) required.Add(cashMap);
            if (receipt.TdsAmount > 0) required.Add(M12MappingCodes.TdsReceivable);
            if (receipt.BankCharges > 0) required.Add(M12MappingCodes.BankCharges);
            if (receipt.AllocatedAmount > 0) required.Add(M12MappingCodes.Receivables);
            if (receipt.AdvanceAmount > 0) required.Add(M12MappingCodes.CustomerAdvances);
            var mapped = await LedgerMappingResolver.Resolve(db, setup, receipt.BranchId,
                branch.Gstin, receipt.ReceiptDate, required, ct);
            var series = setup.Series.SingleOrDefault(x => x.BranchId == receipt.BranchId &&
                x.Document.Equals("Receipt", StringComparison.OrdinalIgnoreCase))
                ?? throw new ValidationException("Configure a Receipt numbering series for this branch before posting.");
            var fyStart = receipt.ReceiptDate.Year - (receipt.ReceiptDate.Month < (setup.StartMonth ?? 4) ? 1 : 0);
            var sequence = (await db.Database.SqlQuery<long>($"""
                INSERT INTO m09_challan_number_counter
                    ("TenantId", "BranchId", "DocumentCode", "FinancialYearStart", "NextNumber")
                VALUES ({tenantId}, {receipt.BranchId}, {"Receipt"}, {fyStart}, 2)
                ON CONFLICT ("TenantId", "BranchId", "DocumentCode", "FinancialYearStart")
                DO UPDATE SET "NextNumber" = m09_challan_number_counter."NextNumber" + 1
                RETURNING "NextNumber" - 1 AS "Value"
                """).ToListAsync(ct)).Single();
            receipt.Number = SetupRules.Number(series, setup.StartMonth ?? 4, receipt.ReceiptDate, sequence);

            var journal = new List<M12LineDraft>();
            void Debit(string code, decimal amount, string label)
            {
                if (amount != 0) journal.Add(new M12LineDraft(mapped[code], null, receipt.BranchId,
                    null, null, null, $"Receipt {receipt.Number} {label}", amount, 0));
            }
            void Credit(string code, Guid? partyId, decimal amount, string label)
            {
                if (amount != 0) journal.Add(new M12LineDraft(mapped[code], partyId, receipt.BranchId,
                    null, null, null, $"Receipt {receipt.Number} {label}", 0, amount));
            }
            Debit(cashMap, receipt.Amount - receipt.TdsAmount - receipt.BankCharges, "cash/bank settlement");
            Debit(M12MappingCodes.TdsReceivable, receipt.TdsAmount, "TDS receivable");
            Debit(M12MappingCodes.BankCharges, receipt.BankCharges, "bank charges");
            Credit(M12MappingCodes.Receivables, receipt.CustomerPartyId, receipt.AllocatedAmount, "invoice allocation");
            Credit(M12MappingCodes.CustomerAdvances, receipt.CustomerPartyId, receipt.AdvanceAmount, "customer advance");
            if (journal.Count < 2)
                throw new ValidationException("Receipt posting must contain balanced debit and credit legs.");

            var now = DateTimeOffset.UtcNow;
            receipt.Status = "Posting";
            receipt.Version++;
            foreach (var invoice in invoices) invoice.Version++;
            var posted = await posting.PostAsync(new M12PostCommand(
                tenantId, actorUserId, receipt.BranchId, receipt.ReceiptDate,
                "Receipt", "M11", receipt.ReceiptId, $"M11:{receipt.ReceiptId}:post",
                $"Customer receipt {receipt.Number}", journal, false), ct);
            receipt.VoucherId = posted.VoucherId;
            receipt.Status = "Posted";
            receipt.PostedAt = now;
            receipt.PostedByUserId = actorUserId;
            db.Add(new M11ReceivableEvent
            {
                TenantId = tenantId, EventId = Guid.NewGuid(), ReceiptId = receipt.ReceiptId,
                ActorUserId = actorUserId, EventType = "Receipt posted",
                DetailJson = JsonSerializer.Serialize(new
                {
                    posted.VoucherId, posted.Number, posted.TotalDebit, posted.TotalCredit,
                    reason = request.Reason.Trim(), mappings = required, allocationCount = links.Count
                }, Json), OccurredAt = now
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ApplicationResult.Ok(new { receipt.ReceiptId, receipt.Number, receipt.Status, voucherId = posted.VoucherId, voucherNumber = posted.Number });
        }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "The receipt or invoice balance changed concurrently; no posting was committed." });
        }
        catch (DbUpdateException)
        {
            return ApplicationResult.Conflict(new { detail = "A concurrent receipt posting or numbering conflict occurred; no posting was committed." });
        }
    }

    public async Task<ApplicationResult> CancelReceiptAsync(
        Guid actorUserId, Guid tenantId, Guid receiptId, M11ReceiptCancelRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var receipt = await db.Set<M11Receipt>().SingleOrDefaultAsync(x => x.ReceiptId == receiptId, ct);
        if (receipt is null) return ApplicationResult.NotFound();
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == receipt.BranchId))
            return ApplicationResult.Forbid();
        if (receipt.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Receipt changed. Reload before cancelling." });
        try
        {
            M11Rules.RequireCancellableReceipt(
                receipt.Status, receipt.VoucherId is not null, receipt.AdvanceRefundedAmount, request.Reason);
        }
        catch (InvalidOperationException ex)
        {
            return ApplicationResult.Conflict(new { detail = ex.Message });
        }

        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        try
        {
            await db.Entry(receipt).ReloadAsync(ct);
            if (receipt.Version != request.Version)
                return ApplicationResult.Conflict(new { detail = "Receipt changed concurrently; reload and retry." });
            M11Rules.RequireCancellableReceipt(
                receipt.Status, receipt.VoucherId is not null, receipt.AdvanceRefundedAmount, request.Reason);

            var now = DateTimeOffset.UtcNow;
            Guid? reversalVoucherId = null;
            string? reversalVoucherNumber = null;
            if (receipt.Status == "Posted" && receipt.VoucherId is { } originalVoucherId)
            {
                var originalLines = await db.Set<M12VoucherLine>().AsNoTracking()
                    .Where(x => x.VoucherId == originalVoucherId)
                    .OrderBy(x => x.VoucherLineId).ToListAsync(ct);
                var reversalLines = M12Rules.ReversalLines(originalLines);
                var reversed = await posting.PostAsync(new M12PostCommand(
                    tenantId, actorUserId, receipt.BranchId,
                    DateOnly.FromDateTime(now.UtcDateTime), "Receipt", "M11", receipt.ReceiptId,
                    $"M11:{receipt.ReceiptId}:cancel",
                    $"Cancellation of receipt {receipt.Number}: {request.Reason.Trim()}",
                    reversalLines, false, originalVoucherId), ct);
                reversalVoucherId = reversed.VoucherId;
                reversalVoucherNumber = reversed.Number;

                var allocInvoiceIds = await db.Set<M11ReceiptAllocation>().AsNoTracking()
                    .Where(x => x.ReceiptId == receipt.ReceiptId).Select(x => x.InvoiceId).Distinct().ToArrayAsync(ct);
                var allocatedInvoices = await db.Set<M10Invoice>()
                    .Where(x => allocInvoiceIds.Contains(x.InvoiceId)).ToListAsync(ct);
                foreach (var inv in allocatedInvoices) inv.Version++;
            }

            receipt.Status = "Cancelled";
            receipt.CancelledAt = now;
            receipt.CancellationReason = request.Reason.Trim();
            receipt.Version++;
            db.Add(new M11ReceivableEvent
            {
                TenantId = tenantId, EventId = Guid.NewGuid(), ReceiptId = receipt.ReceiptId,
                ActorUserId = actorUserId, EventType = "Receipt cancelled",
                DetailJson = JsonSerializer.Serialize(new
                {
                    reason = receipt.CancellationReason, reversalVoucherId, reversalVoucherNumber
                }, Json),
                OccurredAt = now
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ApplicationResult.Ok(new
            {
                receipt.ReceiptId, receipt.Status, reversalVoucherId, reversalVoucherNumber
            });
        }
        catch (InvalidOperationException ex)
        {
            return ApplicationResult.Conflict(new { detail = ex.Message });
        }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "Receipt or invoice changed concurrently; cancellation was not committed." });
        }
    }

    public async Task<ApplicationResult> ChequeActionAsync(
        Guid actorUserId, Guid tenantId, Guid receiptId, M11ChequeActionRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var receipt = await db.Set<M11Receipt>().SingleOrDefaultAsync(x => x.ReceiptId == receiptId, ct);
        if (receipt is null) return ApplicationResult.NotFound();
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == receipt.BranchId))
            return ApplicationResult.Forbid();
        if (receipt.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Receipt changed. Reload before updating cheque status." });
        try
        {
            M11Rules.RequireValidChequeAction(
                receipt.PaymentMethod, receipt.Status, receipt.ChequeStatus, request.Action, request.Reason);
        }
        catch (InvalidOperationException ex)
        {
            return ApplicationResult.Conflict(new { detail = ex.Message });
        }

        var now = DateTimeOffset.UtcNow;
        if (request.Action == "Deposit")
        {
            receipt.ChequeStatus = "Deposited";
            receipt.ChequeDepositedAt = now;
            receipt.Version++;
            db.Add(new M11ReceivableEvent
            {
                TenantId = tenantId, EventId = Guid.NewGuid(), ReceiptId = receipt.ReceiptId,
                ActorUserId = actorUserId, EventType = "Cheque deposited",
                DetailJson = JsonSerializer.Serialize(new { receipt.ReferenceNumber }, Json), OccurredAt = now
            });
            await db.SaveChangesAsync(ct);
            return ApplicationResult.Ok(new { receipt.ReceiptId, receipt.Status, receipt.ChequeStatus, receipt.Version });
        }

        if (request.Action == "Clear")
        {
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
            try
            {
                await db.Entry(receipt).ReloadAsync(ct);
                M11Rules.RequireValidChequeAction(
                    receipt.PaymentMethod, receipt.Status, receipt.ChequeStatus, request.Action, request.Reason);
                var links = await db.Set<M11ReceiptAllocation>().Where(x => x.ReceiptId == receipt.ReceiptId).ToListAsync(ct);
                if (links.Sum(x => x.Amount) != receipt.AllocatedAmount)
                    throw new ValidationException("Receipt allocation rows do not match the saved allocated total.");
                var invoiceIds = links.Select(x => x.InvoiceId).Distinct().ToArray();
                var invoices = await db.Set<M10Invoice>().Where(x => invoiceIds.Contains(x.InvoiceId)).ToListAsync(ct);
                var invoicesById = invoices.ToDictionary(x => x.InvoiceId);
                var outstanding = (await EfReceivablesReadStore.ReadOpenInvoices(db, receipt.CustomerPartyId, receipt.BranchId, scopes, ct))
                    .ToDictionary(x => x.InvoiceId, x => x.Outstanding);
                foreach (var allocation in links)
                {
                    if (!invoicesById.TryGetValue(allocation.InvoiceId, out var invoice) ||
                        invoice.Status != "Posted" || invoice.CustomerPartyId != receipt.CustomerPartyId || invoice.BranchId != receipt.BranchId)
                        throw new ValidationException("Receipt allocations must reference a posted invoice for the same customer and branch.");
                    M11Rules.RequirePostedInvoice(invoice.Status, outstanding.GetValueOrDefault(invoice.InvoiceId), allocation.Amount);
                }

                var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
                var branch = setup.Branches.SingleOrDefault(x => x.Id == receipt.BranchId);
                if (branch is null || string.IsNullOrWhiteSpace(branch.Gstin))
                    throw new ValidationException("Configure a branch GSTIN before clearing the cheque.");

                var required = new List<string>();
                if (receipt.Amount - receipt.TdsAmount - receipt.BankCharges > 0) required.Add(M12MappingCodes.ReceiptCheque);
                if (receipt.TdsAmount > 0) required.Add(M12MappingCodes.TdsReceivable);
                if (receipt.BankCharges > 0) required.Add(M12MappingCodes.BankCharges);
                if (receipt.AllocatedAmount > 0) required.Add(M12MappingCodes.Receivables);
                if (receipt.AdvanceAmount > 0) required.Add(M12MappingCodes.CustomerAdvances);
                var mapped = await LedgerMappingResolver.Resolve(db, setup, receipt.BranchId,
                    branch.Gstin, receipt.ReceiptDate, required, ct);
                var series = setup.Series.SingleOrDefault(x => x.BranchId == receipt.BranchId &&
                    x.Document.Equals("Receipt", StringComparison.OrdinalIgnoreCase))
                    ?? throw new ValidationException("Configure a Receipt numbering series for this branch before posting.");
                var fyStart = receipt.ReceiptDate.Year - (receipt.ReceiptDate.Month < (setup.StartMonth ?? 4) ? 1 : 0);
                var sequence = (await db.Database.SqlQuery<long>($"""
                    INSERT INTO m09_challan_number_counter
                        ("TenantId", "BranchId", "DocumentCode", "FinancialYearStart", "NextNumber")
                    VALUES ({tenantId}, {receipt.BranchId}, {"Receipt"}, {fyStart}, 2)
                    ON CONFLICT ("TenantId", "BranchId", "DocumentCode", "FinancialYearStart")
                    DO UPDATE SET "NextNumber" = m09_challan_number_counter."NextNumber" + 1
                    RETURNING "NextNumber" - 1 AS "Value"
                    """).ToListAsync(ct)).Single();
                receipt.Number = SetupRules.Number(series, setup.StartMonth ?? 4, receipt.ReceiptDate, sequence);

                var journal = new List<M12LineDraft>();
                if (receipt.Amount - receipt.TdsAmount - receipt.BankCharges > 0)
                    journal.Add(new M12LineDraft(mapped[M12MappingCodes.ReceiptCheque], null, receipt.BranchId,
                        null, null, null, $"Cheque receipt {receipt.Number} cleared",
                        receipt.Amount - receipt.TdsAmount - receipt.BankCharges, 0));
                if (receipt.TdsAmount > 0)
                    journal.Add(new M12LineDraft(mapped[M12MappingCodes.TdsReceivable], null, receipt.BranchId,
                        null, null, null, $"Cheque receipt {receipt.Number} TDS receivable", receipt.TdsAmount, 0));
                if (receipt.BankCharges > 0)
                    journal.Add(new M12LineDraft(mapped[M12MappingCodes.BankCharges], null, receipt.BranchId,
                        null, null, null, $"Cheque receipt {receipt.Number} bank charges", receipt.BankCharges, 0));
                if (receipt.AllocatedAmount > 0)
                    journal.Add(new M12LineDraft(mapped[M12MappingCodes.Receivables], receipt.CustomerPartyId, receipt.BranchId,
                        null, null, null, $"Cheque receipt {receipt.Number} invoice allocation", 0, receipt.AllocatedAmount));
                if (receipt.AdvanceAmount > 0)
                    journal.Add(new M12LineDraft(mapped[M12MappingCodes.CustomerAdvances], receipt.CustomerPartyId, receipt.BranchId,
                        null, null, null, $"Cheque receipt {receipt.Number} customer advance", 0, receipt.AdvanceAmount));

                foreach (var invoice in invoices) invoice.Version++;
                var posted = await posting.PostAsync(new M12PostCommand(
                    tenantId, actorUserId, receipt.BranchId, receipt.ReceiptDate,
                    "Receipt", "M11", receipt.ReceiptId, $"M11:{receipt.ReceiptId}:clear",
                    $"Cleared cheque receipt {receipt.Number}", journal, false), ct);
                receipt.VoucherId = posted.VoucherId;
                receipt.Status = "Posted";
                receipt.ChequeStatus = "Cleared";
                receipt.ChequeClearedAt = now;
                receipt.PostedAt = now;
                receipt.PostedByUserId = actorUserId;
                receipt.Version++;
                db.Add(new M11ReceivableEvent
                {
                    TenantId = tenantId, EventId = Guid.NewGuid(), ReceiptId = receipt.ReceiptId,
                    ActorUserId = actorUserId, EventType = "Cheque cleared and posted",
                    DetailJson = JsonSerializer.Serialize(new { posted.VoucherId, posted.Number }, Json), OccurredAt = now
                });
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return ApplicationResult.Ok(new
                {
                    receipt.ReceiptId, receipt.Number, receipt.Status, receipt.ChequeStatus,
                    voucherId = posted.VoucherId, voucherNumber = posted.Number
                });
            }
            catch (InvalidOperationException ex)
            {
                return ApplicationResult.Conflict(new { detail = ex.Message });
            }
        }

        await using var bounceTx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await db.Entry(receipt).ReloadAsync(ct);
        Guid? bounceReversalVoucherId = null;
        if (receipt.Status == "Posted" && receipt.VoucherId is { } origVoucherId)
        {
            var originalLines = await db.Set<M12VoucherLine>().AsNoTracking()
                .Where(x => x.VoucherId == origVoucherId).OrderBy(x => x.VoucherLineId).ToListAsync(ct);
            var reversalLines = M12Rules.ReversalLines(originalLines);
            var reversed = await posting.PostAsync(new M12PostCommand(
                tenantId, actorUserId, receipt.BranchId,
                DateOnly.FromDateTime(now.UtcDateTime), "Receipt", "M11", receipt.ReceiptId,
                $"M11:{receipt.ReceiptId}:bounce",
                $"Cheque bounce reversal for {receipt.Number}: {request.Reason!.Trim()}",
                reversalLines, false, origVoucherId), ct);
            bounceReversalVoucherId = reversed.VoucherId;
        }
        receipt.Status = "Cancelled";
        receipt.ChequeStatus = "Bounced";
        receipt.ChequeBouncedAt = now;
        receipt.CancelledAt = now;
        receipt.CancellationReason = request.Reason!.Trim();
        receipt.Version++;
        Guid? bounceDebitNoteId = null;
        if (request.BounceChargeAmount > 0)
        {
            var bounceNote = new M11Note
            {
                TenantId = tenantId, NoteId = Guid.NewGuid(),
                BranchId = receipt.BranchId, CustomerPartyId = receipt.CustomerPartyId,
                NoteType = "DebitNote", NoteDate = DateOnly.FromDateTime(now.UtcDateTime),
                Status = "Draft", ReasonCategory = "BounceCharge",
                Reason = $"Cheque bounce charge for {receipt.ReferenceNumber}: {request.Reason!.Trim()}",
                TaxTreatment = "Exempt", TaxableAmount = decimal.Round(request.BounceChargeAmount, 2, MidpointRounding.AwayFromZero),
                TaxPercent = 0m, TotalAmount = decimal.Round(request.BounceChargeAmount, 2, MidpointRounding.AwayFromZero),
                IdempotencyKey = $"bounce-dn:{receipt.ReceiptId}",
                CreatedByUserId = actorUserId, CreatedAt = now
            };
            db.Add(bounceNote);
            bounceDebitNoteId = bounceNote.NoteId;
        }
        db.Add(new M11ReceivableEvent
        {
            TenantId = tenantId, EventId = Guid.NewGuid(), ReceiptId = receipt.ReceiptId,
            ActorUserId = actorUserId, EventType = "Cheque bounced",
            DetailJson = JsonSerializer.Serialize(new
            {
                reason = receipt.CancellationReason, bounceReversalVoucherId, bounceDebitNoteId
            }, Json), OccurredAt = now
        });
        await db.SaveChangesAsync(ct);
        await bounceTx.CommitAsync(ct);
        return ApplicationResult.Ok(new
        {
            receipt.ReceiptId, receipt.Status, receipt.ChequeStatus,
            bounceReversalVoucherId, bounceDebitNoteId
        });
    }

    public async Task<ApplicationResult> RefundAdvanceAsync(
        Guid actorUserId, Guid tenantId, Guid receiptId, M11AdvanceRefundRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        try
        {
            var receipt = await db.Set<M11Receipt>()
                .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.ReceiptId == receiptId, ct);
            if (receipt is null) return ApplicationResult.NotFound();
            if (!M11Rules.CanAccessBranch(scopes, receipt.BranchId)) return ApplicationResult.Forbid();

            var reason = request.Reason?.Trim() ?? "";
            var prior = await db.Set<M12Voucher>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == request.IdempotencyKey, ct);
            if (prior is not null)
            {
                if (!MatchesRefundVoucher(prior, receipt, request) ||
                    !await RefundAuditQuery(db, receipt, prior.VoucherId, request).AnyAsync(ct))
                    return ApplicationResult.Conflict(new { detail = "This refund reference belongs to a different transaction." });

                return ApplicationResult.Ok(new
                {
                    receipt.ReceiptId, receipt.AdvanceAmount, receipt.AdvanceRefundedAmount,
                    voucherId = prior.VoucherId, voucherNumber = prior.Number, idempotent = true
                });
            }

            if (receipt.Version != request.Version)
                return ApplicationResult.Conflict(new { detail = "Receipt changed. Reload before refunding advance." });
            var now = DateTimeOffset.UtcNow;
            var businessDate = DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromMinutes(330)).DateTime);
            if (request.RefundDate < receipt.ReceiptDate || request.RefundDate > businessDate ||
                request.RefundDate == default || decimal.Round(request.Amount, 2) != request.Amount)
                throw new ValidationException("Enter a refund date from the receipt date through today and an amount with at most two decimal places.");

            M11Rules.RequireValidAdvanceRefund(
                receipt.Status, receipt.AdvanceAmount, receipt.AdvanceRefundedAmount,
                request.Amount, request.RefundMethod, reason);
            var sourceVouchers = db.Set<M12Voucher>().AsNoTracking().Where(x => x.TenantId == tenantId);
            if (!await sourceVouchers.AnyAsync(x => x.VoucherId == receipt.VoucherId &&
                x.BranchId == receipt.BranchId && x.Status == "Posted" && x.ReversalOfVoucherId == null &&
                x.SourceModule == "M11" && x.SourceEntityId == receiptId && x.VoucherType == "Receipt" &&
                !sourceVouchers.Any(reversal => reversal.ReversalOfVoucherId == x.VoucherId && reversal.Status == "Posted"), ct))
                return ApplicationResult.Conflict(new { detail = "The original posted receipt voucher could not be verified." });

            var narration = $"Advance refund for receipt {receipt.Number}: {reason}";
            if (narration.Length > 1000)
                throw new ValidationException("Shorten the refund reason so it fits on the accounting voucher.");
            var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
            var branch = setup.Branches.SingleOrDefault(x => x.Id == receipt.BranchId);
            if (branch is null || string.IsNullOrWhiteSpace(branch.Gstin))
                throw new ValidationException("Configure a branch GSTIN before refunding an advance.");

            var cashMap = request.RefundMethod == "Cash" ? M12MappingCodes.ReceiptCash : M12MappingCodes.ReceiptBank;
            var mapped = await LedgerMappingResolver.Resolve(db, setup, receipt.BranchId,
                branch.Gstin, request.RefundDate, [M12MappingCodes.CustomerAdvances, cashMap], ct);
            var refundAmt = request.Amount;
            var journal = new M12LineDraft[]
            {
                new(mapped[M12MappingCodes.CustomerAdvances], receipt.CustomerPartyId, receipt.BranchId,
                    null, null, null, $"Advance refund on receipt {receipt.Number}", refundAmt, 0m),
                new(mapped[cashMap], null, receipt.BranchId,
                    null, null, null, $"Advance refund payout ({request.RefundMethod})", 0m, refundAmt)
            };
            var posted = await posting.PostAsync(new M12PostCommand(
                tenantId, actorUserId, receipt.BranchId, request.RefundDate,
                "Payment", "M11", receipt.ReceiptId, request.IdempotencyKey,
                narration, journal, false), ct);
            receipt.AdvanceRefundedAmount += refundAmt;
            receipt.Version++;
            db.Add(new M11ReceivableEvent
            {
                TenantId = tenantId, EventId = Guid.NewGuid(), ReceiptId = receipt.ReceiptId,
                ActorUserId = actorUserId, EventType = "Advance refunded",
                DetailJson = JsonSerializer.Serialize(new
                {
                    amount = refundAmt, method = request.RefundMethod, reason,
                    voucherId = posted.VoucherId, voucherNumber = posted.Number
                }, Json),
                OccurredAt = now
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ApplicationResult.Ok(new
            {
                receipt.ReceiptId, receipt.AdvanceAmount, receipt.AdvanceRefundedAmount,
                voucherId = posted.VoucherId, voucherNumber = posted.Number
            });
        }
        catch (InvalidOperationException ex)
        {
            return ApplicationResult.Conflict(new { detail = ex.Message });
        }
        catch (DbUpdateConcurrencyException)
        {
            return ConcurrentRefundConflict();
        }
        catch (PostgresException ex) when (IsConcurrentRefund(ex))
        {
            return ConcurrentRefundConflict();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && IsConcurrentRefund(pg))
        {
            return ConcurrentRefundConflict();
        }
    }

    internal static bool MatchesRefundVoucher(M12Voucher voucher, M11Receipt receipt, M11AdvanceRefundRequest request) =>
        voucher.TenantId == receipt.TenantId && voucher.SourceModule == "M11" &&
        voucher.SourceEntityId == receipt.ReceiptId && voucher.BranchId == receipt.BranchId &&
        voucher.Status == "Posted" && voucher.VoucherType == "Payment" &&
        voucher.IdempotencyKey == request.IdempotencyKey && voucher.ReversalOfVoucherId == null &&
        voucher.VoucherDate == request.RefundDate && voucher.TotalDebit == request.Amount && voucher.TotalCredit == request.Amount;

    internal static IQueryable<M11ReceivableEvent> RefundAuditQuery(
        BerynxDbContext db, M11Receipt receipt, Guid voucherId, M11AdvanceRefundRequest request)
    {
        var audit = JsonSerializer.Serialize(new { voucherId, amount = request.Amount, method = request.RefundMethod,
            reason = request.Reason?.Trim() ?? "" }, Json);
        return db.Set<M11ReceivableEvent>().AsNoTracking().Where(x => x.TenantId == receipt.TenantId &&
            x.ReceiptId == receipt.ReceiptId && x.EventType == "Advance refunded" && EF.Functions.JsonContains(x.DetailJson, audit));
    }

    private static bool IsConcurrentRefund(PostgresException error) =>
        error.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.UniqueViolation;

    private static ApplicationResult ConcurrentRefundConflict() =>
        ApplicationResult.Conflict(new { detail = "A concurrent update interrupted the refund. Retry the same refund before starting a new one." });

    public async Task<ApplicationResult> CreateNoteDraftAsync(
        Guid actorUserId, Guid tenantId, M11NoteDraftRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        try
        {
            M11Rules.RequireValidNoteDraft(request.NoteType, request.ReasonCategory, request.Reason,
                request.InvoiceId, request.TaxableAmount, request.TaxPercent);
        }
        catch (InvalidOperationException ex)
        {
            return ApplicationResult.Conflict(new { detail = ex.Message });
        }

        var existing = await db.Set<M11Note>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, ct);
        if (existing is not null)
        {
            if (existing.NoteType != request.NoteType || existing.CustomerPartyId != request.CustomerPartyId ||
                existing.BranchId != request.BranchId || existing.TaxableAmount != decimal.Round(request.TaxableAmount, 2, MidpointRounding.AwayFromZero))
                return ApplicationResult.Conflict(new { detail = "Idempotency key was already used for another note." });
            return ApplicationResult.Created($"/api/v1/m11/notes/{existing.NoteId}", existing);
        }

        var customer = await db.Set<M03Party>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.PartyId == request.CustomerPartyId, ct);
        if (customer is null) return ApplicationResult.NotFound(new { detail = "Customer not found." });

        string taxTreatment = request.TaxTreatmentOverride ?? "CGST+SGST";
        if (request.InvoiceId is { } invId)
        {
            var invoice = await db.Set<M10Invoice>().AsNoTracking().SingleOrDefaultAsync(x => x.InvoiceId == invId, ct);
            if (invoice is null || invoice.CustomerPartyId != request.CustomerPartyId ||
                invoice.BranchId != request.BranchId || invoice.Status != "Posted")
                return ApplicationResult.Conflict(new { detail = "Note must reference a posted invoice for the same customer and branch." });
            taxTreatment = request.TaxTreatmentOverride ?? (invoice.TaxTreatment == "Bill of supply" ? "Exempt" : invoice.TaxTreatment);
        }

        var amounts = M11Rules.CalculateNoteAmounts(request.TaxableAmount, request.TaxPercent, taxTreatment);
        var now = DateTimeOffset.UtcNow;
        var note = new M11Note
        {
            TenantId = tenantId, NoteId = Guid.NewGuid(),
            BranchId = request.BranchId, CustomerPartyId = request.CustomerPartyId,
            InvoiceId = request.InvoiceId, NoteType = request.NoteType,
            NoteDate = request.NoteDate, Status = "Draft",
            ReasonCategory = request.ReasonCategory, Reason = request.Reason.Trim(),
            TaxTreatment = taxTreatment,
            TaxableAmount = amounts.Taxable, TaxPercent = request.TaxPercent,
            CgstAmount = amounts.Cgst, SgstAmount = amounts.Sgst, IgstAmount = amounts.Igst,
            RoundOffAmount = amounts.RoundOff, TotalAmount = amounts.Total,
            IdempotencyKey = request.IdempotencyKey,
            CreatedByUserId = actorUserId, CreatedAt = now
        };
        db.Add(note);
        db.Add(new M11NoteEvent
        {
            TenantId = tenantId, EventId = Guid.NewGuid(), NoteId = note.NoteId,
            ActorUserId = actorUserId, EventType = "Note draft created",
            DetailJson = JsonSerializer.Serialize(new { note.NoteType, note.ReasonCategory, note.TotalAmount }, Json),
            OccurredAt = now
        });
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m11/notes/{note.NoteId}", note);
    }

    public async Task<ApplicationResult> PostNoteAsync(
        Guid actorUserId, Guid tenantId, Guid noteId, M11NoteActionRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var note = await db.Set<M11Note>().SingleOrDefaultAsync(x => x.NoteId == noteId, ct);
        if (note is null) return ApplicationResult.NotFound();
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == note.BranchId))
            return ApplicationResult.Forbid();
        if (note.Status == "Posted" && note.VoucherId is { } alreadyVoucher)
            return ApplicationResult.Ok(new { note.NoteId, note.Number, note.Status, voucherId = alreadyVoucher, idempotent = true });
        if (note.Version != request.Version || note.Status != "Draft")
            return ApplicationResult.Conflict(new { detail = "Note changed or is not a draft." });

        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        try
        {
            await db.Entry(note).ReloadAsync(ct);
            if (note.Status == "Posted" && note.VoucherId is { } concurrentVoucher)
                return ApplicationResult.Ok(new { note.NoteId, note.Number, note.Status, voucherId = concurrentVoucher, idempotent = true });

            var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
            var branch = setup.Branches.SingleOrDefault(x => x.Id == note.BranchId);
            if (branch is null || string.IsNullOrWhiteSpace(branch.Gstin))
                throw new ValidationException("Configure a branch GSTIN before posting the note.");

            var required = new List<string> { M12MappingCodes.Receivables, M12MappingCodes.Revenue };
            if (note.CgstAmount > 0) required.Add(M12MappingCodes.OutputCgst);
            if (note.SgstAmount > 0) required.Add(M12MappingCodes.OutputSgst);
            if (note.IgstAmount > 0) required.Add(M12MappingCodes.OutputIgst);
            if (note.RoundOffAmount != 0) required.Add(M12MappingCodes.RoundOff);
            var mapped = await LedgerMappingResolver.Resolve(db, setup, note.BranchId,
                branch.Gstin, note.NoteDate, required, ct);

            var docCode = note.NoteType == "CreditNote" ? "CreditNote" : "DebitNote";
            var series = setup.Series.SingleOrDefault(x => x.BranchId == note.BranchId &&
                x.Document.Equals(docCode, StringComparison.OrdinalIgnoreCase))
                ?? throw new ValidationException($"Configure a {docCode} numbering series for this branch before posting.");
            var fyStart = note.NoteDate.Year - (note.NoteDate.Month < (setup.StartMonth ?? 4) ? 1 : 0);
            var sequence = (await db.Database.SqlQuery<long>($"""
                INSERT INTO m09_challan_number_counter
                    ("TenantId", "BranchId", "DocumentCode", "FinancialYearStart", "NextNumber")
                VALUES ({tenantId}, {note.BranchId}, {docCode}, {fyStart}, 2)
                ON CONFLICT ("TenantId", "BranchId", "DocumentCode", "FinancialYearStart")
                DO UPDATE SET "NextNumber" = m09_challan_number_counter."NextNumber" + 1
                RETURNING "NextNumber" - 1 AS "Value"
                """).ToListAsync(ct)).Single();
            note.Number = SetupRules.Number(series, setup.StartMonth ?? 4, note.NoteDate, sequence);

            var journal = new List<M12LineDraft>();
            var isCredit = note.NoteType == "CreditNote";
            void AddLeg(string code, Guid? partyId, decimal amount, bool isDebitLeg, string label)
            {
                if (amount == 0) return;
                journal.Add(new M12LineDraft(mapped[code], partyId, note.BranchId, null, null, null,
                    $"{note.NoteType} {note.Number} {label}", isDebitLeg ? amount : 0m, isDebitLeg ? 0m : amount));
            }
            AddLeg(M12MappingCodes.Receivables, note.CustomerPartyId, note.TotalAmount, !isCredit, "party receivable");
            AddLeg(M12MappingCodes.Revenue, null, note.TaxableAmount, isCredit, "taxable value");
            AddLeg(M12MappingCodes.OutputCgst, null, note.CgstAmount, isCredit, "output CGST");
            AddLeg(M12MappingCodes.OutputSgst, null, note.SgstAmount, isCredit, "output SGST");
            AddLeg(M12MappingCodes.OutputIgst, null, note.IgstAmount, isCredit, "output IGST");
            if (note.RoundOffAmount != 0)
            {
                var roundDebit = isCredit ? note.RoundOffAmount > 0 : note.RoundOffAmount < 0;
                AddLeg(M12MappingCodes.RoundOff, null, Math.Abs(note.RoundOffAmount), roundDebit, "round off");
            }

            var posted = await posting.PostAsync(new M12PostCommand(
                tenantId, actorUserId, note.BranchId, note.NoteDate,
                docCode, "M11", note.NoteId, $"M11:{note.NoteId}:post",
                $"{note.NoteType} {note.Number}: {note.Reason}", journal, false), ct);

            var now = DateTimeOffset.UtcNow;
            note.VoucherId = posted.VoucherId;
            note.Status = "Posted";
            note.PostedAt = now;
            note.PostedByUserId = actorUserId;
            note.Version++;
            db.Add(new M11NoteEvent
            {
                TenantId = tenantId, EventId = Guid.NewGuid(), NoteId = note.NoteId,
                ActorUserId = actorUserId, EventType = "Note posted",
                DetailJson = JsonSerializer.Serialize(new { posted.VoucherId, posted.Number, request.Reason }, Json),
                OccurredAt = now
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ApplicationResult.Ok(new { note.NoteId, note.Number, note.Status, voucherId = posted.VoucherId, voucherNumber = posted.Number });
        }
        catch (InvalidOperationException ex)
        {
            return ApplicationResult.Conflict(new { detail = ex.Message });
        }
    }

    public async Task<ApplicationResult> CancelNoteAsync(
        Guid actorUserId, Guid tenantId, Guid noteId, M11NoteActionRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var note = await db.Set<M11Note>().SingleOrDefaultAsync(x => x.NoteId == noteId, ct);
        if (note is null) return ApplicationResult.NotFound();
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == note.BranchId))
            return ApplicationResult.Forbid();
        if (note.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Note changed. Reload before cancelling." });
        if (note.Status == "Cancelled")
            return ApplicationResult.Conflict(new { detail = "Note is already cancelled." });

        var now = DateTimeOffset.UtcNow;
        if (note.Status == "Posted" && note.VoucherId is { } originalVoucherId)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
            var originalLines = await db.Set<M12VoucherLine>().AsNoTracking()
                .Where(x => x.VoucherId == originalVoucherId).OrderBy(x => x.VoucherLineId).ToListAsync(ct);
            var reversalLines = M12Rules.ReversalLines(originalLines);
            var reversed = await posting.PostAsync(new M12PostCommand(
                tenantId, actorUserId, note.BranchId,
                DateOnly.FromDateTime(now.UtcDateTime), note.NoteType, "M11", note.NoteId,
                $"M11:{note.NoteId}:cancel",
                $"Cancellation of {note.NoteType} {note.Number}: {request.Reason.Trim()}",
                reversalLines, false, originalVoucherId), ct);
            note.Status = "Cancelled";
            note.CancelledAt = now;
            note.CancellationReason = request.Reason.Trim();
            note.Version++;
            db.Add(new M11NoteEvent
            {
                TenantId = tenantId, EventId = Guid.NewGuid(), NoteId = note.NoteId,
                ActorUserId = actorUserId, EventType = "Posted note cancelled",
                DetailJson = JsonSerializer.Serialize(new { reason = note.CancellationReason, reversalVoucherId = reversed.VoucherId }, Json),
                OccurredAt = now
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ApplicationResult.Ok(new { note.NoteId, note.Status, reversalVoucherId = reversed.VoucherId });
        }

        note.Status = "Cancelled";
        note.CancelledAt = now;
        note.CancellationReason = request.Reason.Trim();
        note.Version++;
        db.Add(new M11NoteEvent
        {
            TenantId = tenantId, EventId = Guid.NewGuid(), NoteId = note.NoteId,
            ActorUserId = actorUserId, EventType = "Draft note cancelled",
            DetailJson = JsonSerializer.Serialize(new { reason = note.CancellationReason }, Json),
            OccurredAt = now
        });
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { note.NoteId, note.Status });
    }

    public async Task<ApplicationResult> CreatePromiseAsync(
        Guid actorUserId, Guid tenantId, M11PromiseWrite request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var customer = await db.Set<M03Party>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.PartyId == request.CustomerPartyId, ct);
        if (customer is null) return ApplicationResult.NotFound();
        if (request.InvoiceId is { } invoiceId)
        {
            var invoice = await db.Set<M10Invoice>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.InvoiceId == invoiceId, ct);
            if (invoice is null || invoice.CustomerPartyId != request.CustomerPartyId ||
                invoice.BranchId != request.BranchId || invoice.Status != "Posted")
                return ApplicationResult.Conflict(new { detail = "Promise must reference a posted invoice for this customer." });
        }
        var promise = new M11PromiseToPay
        {
            TenantId = tenantId, PromiseId = Guid.NewGuid(),
            CustomerPartyId = request.CustomerPartyId, BranchId = request.BranchId,
            InvoiceId = request.InvoiceId,
            PromiseDate = request.PromiseDate, Amount = request.Amount,
            Outcome = "Open", Notes = request.Notes?.Trim() ?? "",
            CreatedByUserId = actorUserId, CreatedAt = DateTimeOffset.UtcNow
        };
        db.Add(promise);
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m11/promises/{promise.PromiseId}", promise);
    }

    // â”€â”€ BR-M11-11: Bank reconciliation â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    public async Task<ApplicationResult> ReconcileReceiptAsync(
        Guid actorUserId, Guid tenantId, Guid receiptId,
        M11ReconcileReceiptRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var receipt = await db.Set<M11Receipt>()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.ReceiptId == receiptId, ct);
        if (receipt is null) return ApplicationResult.NotFound();
        if (!M11Rules.CanAccessBranch(scopes, receipt.BranchId)) return ApplicationResult.Forbid();
        if (receipt.Status != "Posted")
            return ApplicationResult.Conflict(new { detail = "Only posted receipts can be reconciled." });
        if (receipt.IsReconciled)
            return ApplicationResult.Conflict(new { detail = "Receipt is already reconciled." });
        if (request.Version != receipt.Version)
            return ApplicationResult.Conflict(new { detail = "Concurrency conflict â€” please reload the receipt." });

        if (request.BankDate == default || request.BankReference?.Trim().Length > 100)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["bankDate"] = ["Supply a bank date and a reference of up to 100 characters."] });
        db.Add(new M11ReceivableEvent { TenantId = tenantId, EventId = Guid.NewGuid(), ReceiptId = receiptId,
            ActorUserId = actorUserId, OccurredAt = DateTimeOffset.UtcNow, EventType = "Receipt reconciled",
            DetailJson = JsonSerializer.Serialize(new { request.BankDate, request.BankReference }, Json) });
        receipt.IsReconciled = true;
        receipt.BankDate = request.BankDate;
        receipt.BankReference = request.BankReference?.Trim();
        receipt.Version++;
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { receipt.ReceiptId, receipt.IsReconciled, receipt.BankDate, receipt.Version });
    }

    // â”€â”€ BR-M11-08: Write-off approval â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    public async Task<ApplicationResult> WriteOffReceiptAsync(
        Guid actorUserId, Guid tenantId, Guid receiptId,
        M11WriteOffRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        try
        {
            var receipt = await db.Set<M11Receipt>().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.ReceiptId == receiptId, ct);
            if (receipt is null) return ApplicationResult.NotFound();
            if (!M11Rules.CanAccessBranch(scopes, receipt.BranchId)) return ApplicationResult.Forbid();
            var reason = request.Reason?.Trim();
            if (!M11Rules.ValidWriteOff(request.Amount, reason))
                return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> {
                    ["writeOff"] = ["Enter a positive amount with up to two decimal places and a reason of up to 1000 characters."] });
            if (receipt.Status != "Posted") return ApplicationResult.Conflict(new { detail = "Select a posted receipt." });
            var invoiceId = request.InvoiceId;
            if (invoiceId is null)
            {
                var linked = await db.Set<M11ReceiptAllocation>().Where(x => x.ReceiptId == receiptId)
                    .Select(x => x.InvoiceId).Distinct().Take(2).ToListAsync(ct);
                if (linked.Count != 1) return ApplicationResult.Conflict(new { detail = "Select the invoice for this write-off." });
                invoiceId = linked[0];
            }
            if (receipt.WrittenOffAmount.HasValue)
            {
                if (receipt.WriteOffVoucherId.HasValue && receipt.WriteOffInvoiceId == invoiceId &&
                    receipt.WrittenOffAmount == request.Amount && receipt.WriteOffReason == reason)
                    return ApplicationResult.Ok(new { receipt.WriteOffVoucherId, receipt.WriteOffApprovalId, receipt.Version });
                return ApplicationResult.Conflict(new { detail = "A write-off is already recorded. Review the existing record." });
            }
            if (receipt.Version != request.Version) return ApplicationResult.Conflict(new { detail = "Receipt changed. Reload it." });
            var invoices = await EfReceivablesReadStore.ReadOpenInvoices(db, receipt.CustomerPartyId, receipt.BranchId, scopes, ct);
            var invoice = invoices.SingleOrDefault(x => x.InvoiceId == invoiceId);
            if (invoice is null || request.Amount > invoice.Outstanding)
                return ApplicationResult.Conflict(new { detail = "Write-off exceeds the open invoice balance for this customer and branch." });

            var snapshot = JsonSerializer.SerializeToElement(new { receiptId, receipt.BranchId, receipt.CustomerPartyId,
                invoiceId, invoice.Number, invoice.InvoiceDate, invoice.DueDate, invoice.Outstanding, receipt.Version,
                amount = request.Amount, reason, treatment = M12MappingCodes.BadDebtsNoGstAdjustment }, Json);
            const string sourceType = "ReceiptWriteOff";
            var approval = await db.Set<M02ApprovalRequest>().Where(x => x.SourceType == sourceType && x.SourceId == receiptId)
                .OrderByDescending(x => x.CreatedAt).FirstOrDefaultAsync(ct);
            if (approval is null || !JsonElement.DeepEquals(JsonDocument.Parse(approval.Snapshot).RootElement, snapshot))
            {
                var id = await approvals.Submit(new ApprovalSubmission(sourceType, receiptId, receipt.BranchId, null,
                    actorUserId, request.Amount, null, null, null, snapshot), ct);
                if (id is null) return ApplicationResult.Conflict(new { detail = "Configure a matching ReceiptWriteOff approval rule." });
                await transaction.CommitAsync(ct);
                return ApplicationResult.Accepted($"/api/v1/m02/approvals/{id}", new { approvalId = id, status = "Pending" });
            }
            if (approval.Status == "Pending")
                return ApplicationResult.Accepted($"/api/v1/m02/approvals/{approval.RequestId}", new { approvalId = approval.RequestId, approval.Status });
            if (approval.Status != "Approved" || approval.Amount != request.Amount || approval.BranchId != receipt.BranchId)
                return ApplicationResult.Conflict(new { detail = "This write-off does not have a matching final approval." });

            var now = DateTimeOffset.UtcNow;
            var date = DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromMinutes(330)).DateTime);
            var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
            var branch = setup.Branches.Single(x => x.Id == receipt.BranchId);
            var ledger = await LedgerMappingResolver.Resolve(db, setup, branch.Id, branch.Gstin, date,
                [M12MappingCodes.BadDebtsNoGstAdjustment, M12MappingCodes.Receivables], ct);
            var narration = $"Approved write-off for invoice {invoice.Number}";
            var posted = await posting.PostAsync(new M12PostCommand(tenantId, actorUserId, branch.Id, date, "Journal",
                "M11", receiptId, $"M11:{receiptId}:writeoff", narration, [
                    new(ledger[M12MappingCodes.BadDebtsNoGstAdjustment], null, branch.Id, null, null, null, narration, request.Amount, 0),
                    new(ledger[M12MappingCodes.Receivables], receipt.CustomerPartyId, branch.Id, null, null, null, narration, 0, request.Amount)
                ], false), ct);
            receipt.WriteOffReason = reason;
            receipt.WrittenOffAmount = request.Amount;
            receipt.WriteOffAt = now;
            receipt.WriteOffByUserId = actorUserId;
            receipt.WriteOffApprovalId = approval.RequestId;
            receipt.WriteOffInvoiceId = invoiceId;
            receipt.WriteOffVoucherId = posted.VoucherId;
            receipt.Version++;
            db.Add(new M11ReceivableEvent { TenantId = tenantId, EventId = Guid.NewGuid(), ReceiptId = receiptId,
                ActorUserId = actorUserId, EventType = "Approved write-off posted", OccurredAt = now,
                DetailJson = JsonSerializer.Serialize(new { approval.RequestId, posted.VoucherId, invoiceId, request.Amount, reason }, Json) });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ApplicationResult.Ok(new { receipt.WriteOffVoucherId, receipt.WriteOffApprovalId, receipt.Version });
        }
        catch (InvalidOperationException ex) { return ApplicationResult.Conflict(new { detail = ex.Message }); }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == "40001") {
            return ApplicationResult.Conflict(new { detail = "Concurrent financial update. Reload and retry." });
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "40001" }) {
            return ApplicationResult.Conflict(new { detail = "Concurrent financial update. Reload and retry." });
        }
    }
}
