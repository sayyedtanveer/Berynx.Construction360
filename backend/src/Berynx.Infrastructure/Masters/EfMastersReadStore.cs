using Berynx.Application.Masters;
using Berynx.Application.Tenancy;
using Berynx.Domain.Accounting;
using Berynx.Domain.Crm;
using Berynx.Domain.Delivery;
using Berynx.Domain.Documents;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Quotations;
using Berynx.Domain.Receivables;
using Berynx.Domain.SalesOrders;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Berynx.Domain.Masters.Policies;
using Berynx.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Masters;

public sealed class EfMastersReadStore(
    BerynxDbContext db,
    IMasterService masters,
    ITenantModuleAccess access,
    IM03CreditFactsProvider creditFactsProvider,
    IDataProtectionProvider dataProtection,
    OnboardingStore onboarding) : IMastersReadStore
{
    public async Task<object> ListImportHistory(string entityType, CancellationToken ct) =>
        await db.Set<M03ImportBatch>().AsNoTracking()
            .Where(batch => batch.EntityType == entityType)
            .OrderByDescending(batch => batch.CreatedAt).ThenBy(batch => batch.BatchId)
            .Take(50)
            .Select(batch => new
            {
                batch.BatchId,
                batch.Status,
                batch.CreatedAt,
                batch.ConfirmedAt,
                batch.UndoneAt,
                errorCount = db.Set<M03ImportRowError>().Count(error => error.BatchId == batch.BatchId)
            })
            .ToArrayAsync(ct);

    public async Task<object> ListParties(string? role, string? search, CancellationToken ct)
    {
        var query = db.Set<M03Party>().AsNoTracking().Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var value = search.Trim().ToLowerInvariant();
            query = query.Where(x => x.LegalName.ToLower().Contains(value) ||
                (x.TradeName != null && x.TradeName.ToLower().Contains(value)) ||
                (x.Gstin != null && x.Gstin.Contains(search.Trim().ToUpper())));
        }
        var parties = await query.OrderBy(x => x.LegalName).Take(500).ToListAsync(ct);
        var roles = await db.Set<M03PartyRole>().AsNoTracking()
            .Where(x => parties.Select(p => p.PartyId).Contains(x.PartyId))
            .ToListAsync(ct);
        var filtered = parties.Where(p => string.IsNullOrWhiteSpace(role) ||
            roles.Any(r => r.PartyId == p.PartyId && r.RoleCode == role));
        return filtered.Select(p => new
        {
            p.PartyId, p.LegalName, p.TradeName, p.PartyType, p.Gstin, p.Pan, p.City, p.StateCode,
            p.CustomerCategory, p.CustomerGroup, p.SalespersonUserId, p.TagsJson, p.BillingAddress,
            p.PaymentTermId, p.DefaultPriceListId,
            p.CreditLimit, p.CreditDays, p.CreditPolicy, p.CreditStatus, p.BillingMode,
            p.IsMsme, p.UdyamNumber, p.TdsCategory, p.Version,
            roles = roles.Where(r => r.PartyId == p.PartyId).Select(r => r.RoleCode)
        });
    }

    public async Task<object> FindPartyDuplicates(Guid partyId, CancellationToken ct)
    {
        var party = await db.Set<M03Party>().SingleOrDefaultAsync(x => x.PartyId == partyId, ct)
            ?? throw new KeyNotFoundException("Party was not found.");
        return await FindDuplicatesAsync(db, party, ct);
    }

    public async Task<object> FindPartyMobileDuplicates(string mobile, CancellationToken ct)
    {
        var normalized = MasterNormalizationPolicy.NormalizeMobile(mobile);
        return await db.Set<M03Contact>().AsNoTracking().Where(x => x.IsActive && x.Mobile == normalized)
            .Select(x => new { x.PartyId, x.ContactId, x.Name, x.Mobile }).ToListAsync(ct);
    }

    private sealed record CustomerReference(Guid Id, string Number, string Status);

    public async Task<object> GetCustomer360(Guid partyId, M02User user, CancellationToken ct)
    {
        var party = await db.Set<M03Party>().AsNoTracking().SingleOrDefaultAsync(x => x.PartyId == partyId, ct)
            ?? throw new KeyNotFoundException("Customer was not found.");
        if (!await db.Set<M03PartyRole>().AnyAsync(x => x.PartyId == partyId && x.RoleCode == "Customer", ct))
            throw new KeyNotFoundException("Customer was not found.");
        var sites = await db.Set<M03Site>().AsNoTracking().Where(x => x.CustomerPartyId == partyId)
            .OrderBy(x => x.Name).ToListAsync(ct);
        var contacts = await db.Set<M03Contact>().AsNoTracking().Where(x => x.PartyId == partyId)
            .OrderBy(x => x.Name).ToListAsync(ct);
        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);
        var pricingAgreements = await db.Set<M03PriceList>().AsNoTracking()
            .Where(x => x.IsActive && x.ValidFrom <= today && (x.ValidTo == null || x.ValidTo >= today) &&
                (x.CustomerPartyId == partyId ||
                 (x.CustomerPartyId == null && x.CustomerGroup != null && x.CustomerGroup == party.CustomerGroup) ||
                 x.IsDefault))
            .OrderByDescending(x => x.CustomerPartyId == partyId)
            .ThenByDescending(x => x.ValidFrom)
            .Select(x => new { x.PriceListId, x.Name, x.CustomerPartyId, x.CustomerGroup, x.IsDefault, x.ValidFrom, x.ValidTo })
            .ToListAsync(ct);
        var canViewAudit = await masters.HasTenantWidePermission(user.UserId, "audit.view", ct);
        var siteIds = sites.Select(x => x.SiteId).ToArray();
        var contactIds = contacts.Select(x => x.ContactId).ToArray();
        var activity = canViewAudit
            ? await db.Set<M02AuditEvent>().AsNoTracking()
                .Where(x => (x.EntityType == "M03Party" && x.EntityId == partyId) ||
                    (x.EntityType == "M03Site" && siteIds.Contains(x.EntityId ?? Guid.Empty)) ||
                    (x.EntityType == "M03Contact" && contactIds.Contains(x.EntityId ?? Guid.Empty)))
                .OrderByDescending(x => x.At).Take(100)
                .Select(x => new { x.EventId, x.At, x.ActorSubject, x.Action, x.EntityType, x.EntityId, x.Reason })
                .ToListAsync(ct)
            : [];
        var facts = await creditFactsProvider.GetFacts(partyId, ct);
        var creditDecision = M03CreditControl.Evaluate(
            new M03CreditProfile(party.PartyId, party.CreditLimit, party.CreditDays,
                party.CreditPolicy, party.CreditStatus),
            facts, 0m, await masters.HasTenantWidePermission(user.UserId, "credit.override", ct));
        async Task<bool> CanRead(string module, string permission)
        {
            try { return await access.CanAccess(module, user.UserId, permission, null, null, null, ct, write: false); }
            catch (UnauthorizedAccessException) { return false; }
        }

        var sections = new Dictionary<string, CustomerReference[]>();
        var orders = db.Set<M06SalesOrder>().Where(x => x.CustomerPartyId == partyId);
        var invoices = db.Set<M10Invoice>().Where(x => x.CustomerPartyId == partyId);
        var receipts = db.Set<M11Receipt>().Where(x => x.CustomerPartyId == partyId);
        var trips = from trip in db.Set<M08Trip>()
                    join pour in db.Set<M08Pour>() on trip.PourId equals pour.PourId
                    where orders.Any(o => o.SalesOrderId == pour.SalesOrderId)
                    select trip;
        DateOnly? lastOrder = null;
        decimal? sales = null, collections = null;
        if (await CanRead("M04", "m04.enquiries.view"))
            sections["Enquiries"] = await db.Set<M04Enquiry>().Where(x => x.CustomerPartyId == partyId)
                .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.EnquiryId).Take(100)
                .Select(x => new CustomerReference(x.EnquiryId,x.Number,x.Status)).ToArrayAsync(ct);
        if (await CanRead("M05", "m05.quotations.view"))
            sections["Quotations"] = await db.Set<M05Quotation>().Where(x => x.CustomerPartyId == partyId)
                .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.QuotationId).Take(100)
                .Select(x => new CustomerReference(x.QuotationId,x.Number ?? "Draft quotation",x.Status)).ToArrayAsync(ct);
        if (await CanRead("M06", "m06.orders.view"))
        {
            sections["Orders"] = await orders.OrderByDescending(x => x.OrderDate).ThenBy(x => x.SalesOrderId).Take(100)
                .Select(x => new CustomerReference(x.SalesOrderId,x.Number,x.Status)).ToArrayAsync(ct);
            lastOrder = await orders.Where(x => x.ConfirmedAt != null && x.CancelledAt == null).MaxAsync(x => (DateOnly?)x.OrderDate, ct);
        }
        var dispatch = await CanRead("M08","m08.dispatch.view");
        if (dispatch)
            sections["Deliveries"] = await trips.OrderByDescending(x => x.DispatchedAt).ThenBy(x => x.TripId).Take(100)
                .Select(x => new CustomerReference(x.TripId,x.Number,x.Status)).ToArrayAsync(ct);
        if (await CanRead("M10","m10.invoices.view"))
        {
            sections["Invoices"] = await invoices.OrderByDescending(x => x.InvoiceDate).ThenBy(x => x.InvoiceId).Take(100)
                .Select(x => new CustomerReference(x.InvoiceId,x.Number,x.Status)).ToArrayAsync(ct);
            var setup = OnboardingStore.Decode(await onboarding.Current());
            if (setup.StartMonth is int month && month is >= 1 and <= 12)
            {
                var start = new DateOnly(today.Year - (today.Month < month ? 1 : 0), month, 1);
                sales = await invoices.Where(x => x.Status == "Posted" && x.InvoiceDate >= start && x.InvoiceDate <= today)
                    .SumAsync(x => x.TaxableAmount, ct);
            }
        }
        if (await CanRead("M11","m11.receipts.view"))
        {
            sections["Receipts"] = await receipts.OrderByDescending(x => x.ReceiptDate).ThenBy(x => x.ReceiptId).Take(100)
                .Select(x => new CustomerReference(x.ReceiptId,x.Number,x.Status)).ToArrayAsync(ct);
            collections = await receipts.Where(x => x.Status == "Posted").SumAsync(x => x.Amount - x.AdvanceRefundedAmount, ct);
        }
        if (await CanRead("M12","m12.vouchers.view"))
            sections["Ledger"] = await db.Set<M12Voucher>().Where(v => db.Set<M12VoucherLine>()
                .Any(l => l.VoucherId == v.VoucherId && l.PartyId == partyId))
                .OrderByDescending(v => v.VoucherDate).ThenBy(v => v.VoucherId).Take(100)
                .Select(v => new CustomerReference(v.VoucherId,v.Number,v.Status)).ToArrayAsync(ct);
        if (dispatch && await CanRead("M08","m08.evidence.review") && await CanRead("M18","m18.documents.view"))
            sections["Documents"] = await db.Set<M18Document>().Where(d => d.IsCurrent && d.ScanStatus == "Clean" &&
                d.StorageStatus == "Available" && trips.Any(t => t.TripId == d.TripId && t.BranchId == d.BranchId))
                .OrderByDescending(d => d.UploadedAt).ThenBy(d => d.DocumentId).Take(100)
                .Select(d => new CustomerReference(d.DocumentId,d.OriginalFileName,d.Purpose)).ToArrayAsync(ct);
        var showProfit = await masters.HasTenantWidePermission(user.UserId, "global.view_cost", ct);
        return new
        {
            party = new
            {
                party.PartyId, party.LegalName, party.TradeName, party.PartyType, party.Gstin, party.Pan,
                party.City, party.StateCode, party.BillingAddress, party.CustomerCategory, party.CustomerGroup,
                party.SalespersonUserId, party.TagsJson, party.PaymentTermId, party.DefaultPriceListId,
                party.CreditLimit, party.CreditDays, party.CreditPolicy, party.CreditStatus,
                party.IsActive, party.Version
            },
            sites,
            contacts,
            pricingAgreements,
            activity,
            activityAvailable = canViewAudit,
            creditDecision,
            creditFacts = new
            {
                available = facts.Available,
                outstanding = facts.Outstanding,
                overdue = facts.Overdue,
                unavailableReason = facts.Available ? null : facts.UnavailableReason
            },
            metrics = new
            {
                lastOrderAt = lastOrder, ytdSales = sales, collections,
                creditUsedPercent = party.CreditLimit > 0 ? 100m * creditDecision.ProjectedExposure / party.CreditLimit : null,
                showProfit, ytdProfit = (decimal?)null,
                profitReason = showProfit ? "Customer-attributed cost of sales is unavailable." : null
            },
            sections

        };
    }

    public async Task<object> ListPartyBankAccounts(Guid partyId, Guid tenantId, CancellationToken ct)
    {
        if (!await db.Set<M03Party>().AnyAsync(x => x.PartyId == partyId, ct))
            throw new KeyNotFoundException("Party was not found.");
        var protector = dataProtection.CreateProtector($"Berynx.M03.PartyBank.{tenantId}");
        var rows = await db.Set<M03PartyBankAccount>().AsNoTracking()
            .Where(x => x.PartyId == partyId && x.IsActive).ToListAsync(ct);
        return rows.Select(x => new
        {
            x.BankAccountId, x.PartyId, x.AccountHolder, x.Ifsc, x.BankName, x.IsPrimary, x.Version,
            maskedAccountNumber = MasterNormalizationPolicy.Mask(protector.Unprotect(x.AccountNumberProtected))
        });
    }

    public async Task<object> PartyBankAccountAudit(Guid partyId, CancellationToken ct)
    {
        if (!await db.Set<M03Party>().AnyAsync(x => x.PartyId == partyId, ct))
            throw new KeyNotFoundException("Party was not found.");
        var accountIds = await db.Set<M03PartyBankAccount>().AsNoTracking()
            .Where(x => x.PartyId == partyId).Select(x => x.BankAccountId).ToArrayAsync(ct);
        return await db.Set<M02AuditEvent>().AsNoTracking()
            .Where(x => x.EntityType == "M03PartyBankAccount" && accountIds.Contains(x.EntityId!.Value))
            .OrderByDescending(x => x.At).Take(100)
            .Select(x => new { x.EventId, x.At, x.ActorSubject, x.Action, x.Reason, x.EntityId })
            .ToListAsync(ct);
    }

    public async Task<object> ListSites(Guid? customerPartyId, M02User user, CancellationToken ct)
    {
        var sites = await db.Set<M03Site>().AsNoTracking().Where(x =>
                x.Status == "Active" && (customerPartyId == null || x.CustomerPartyId == customerPartyId))
            .OrderBy(x => x.Name).Take(500).ToListAsync(ct);
        var allowed = new List<M03Site>();
        foreach (var site in sites)
        {
            if (await HasBranchScope(user, "masters.view", site.BranchId, site.DefaultPlantId, ct))
                allowed.Add(site);
        }
        return allowed;
    }

    public async Task<object> ListContacts(Guid? partyId, CancellationToken ct) =>
        await db.Set<M03Contact>().AsNoTracking()
            .Where(x => x.IsActive && (partyId == null || x.PartyId == partyId))
            .OrderBy(x => x.Name).Take(1000).ToListAsync(ct);

    public async Task<object> ListPlants(M02User user, CancellationToken ct)
    {
        var rows = await db.Set<M03Plant>().AsNoTracking().Where(x => x.IsActive)
            .OrderBy(x => x.Name).Take(500).ToListAsync(ct);
        var allowed = new List<M03Plant>();
        foreach (var row in rows)
        {
            if (await HasBranchScope(user, "masters.view", row.BranchId, row.PlantId, ct))
                allowed.Add(row);
        }
        return allowed;
    }

    public async Task<object> ListProducts(string? category, string? search, bool includeInactive, CancellationToken ct)
    {
        var query = db.Set<M03Product>().AsNoTracking();
        if (!includeInactive) query = query.Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(x => x.Category == category);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var value = search.Trim().ToLowerInvariant();
            query = query.Where(x => x.Name.ToLower().Contains(value) || x.Code.ToLower().Contains(value) ||
                x.HsnCode.Contains(search.Trim()));
        }
        return await query.OrderBy(x => x.Name).Take(1000).ToListAsync(ct);
    }

    public async Task<object> ListTaxRates(string? hsnCode, DateOnly? asOf, CancellationToken ct)
    {
        var query = db.Set<M03TaxRate>().AsNoTracking().Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(hsnCode)) query = query.Where(x => x.HsnCode == hsnCode.Trim());
        if (asOf is { } date)
            query = query.Where(x => x.EffectiveFrom <= date && (x.EffectiveTo == null || x.EffectiveTo >= date));
        return await query.OrderBy(x => x.HsnCode).ThenByDescending(x => x.EffectiveFrom).ToListAsync(ct);
    }

    public async Task<object> ListCategoryTaxOverrides(Guid? productId, CancellationToken ct) =>
        await db.Set<M03CategoryTaxOverride>().AsNoTracking()
            .Where(x => productId == null || x.ProductId == productId)
            .OrderBy(x => x.ProductId).ThenBy(x => x.CustomerCategory).ThenByDescending(x => x.EffectiveFrom)
            .ToListAsync(ct);

    public async Task<object> ListPriceLists(CancellationToken ct) =>
        await db.Set<M03PriceList>().AsNoTracking().OrderBy(x => x.Name).Take(500).ToListAsync(ct);

    public async Task<object> ListPriceLines(Guid priceListId, bool canViewCost, CancellationToken ct)
    {
        if (!await db.Set<M03PriceList>().AnyAsync(x => x.PriceListId == priceListId, ct))
            throw new KeyNotFoundException("Price list was not found.");
        return await db.Set<M03PriceListLine>().AsNoTracking()
            .Where(x => x.PriceListId == priceListId)
            .OrderBy(x => x.ProductId)
            .Select(x => new
            {
                x.PriceListLineId, x.PriceListId, x.ProductId, x.Rate,
                minimumRate = canViewCost ? x.MinimumRate : null,
                minimumMarginPercent = canViewCost ? x.MinimumMarginPercent : null,
                x.Version
            }).ToListAsync(ct);
    }

    public async Task<object> ListRmcRateCards(Guid? productId, CancellationToken ct) =>
        await db.Set<M03RmcRateCard>().AsNoTracking().Where(x => productId == null || x.ProductId == productId)
            .OrderBy(x => x.Grade).ThenBy(x => x.SlumpBand).ThenBy(x => x.AdmixtureCode).ThenBy(x => x.PumpType)
            .Take(1000).ToListAsync(ct);

    public async Task<object> ListVehicles(bool includeInactive, CancellationToken ct)
    {
        var rows = db.Set<M03Vehicle>().AsNoTracking();
        if (!includeInactive) rows = rows.Where(x => x.IsActive);
        return await rows.OrderBy(x => x.RegistrationNumber).Take(1000).ToListAsync(ct);
    }

    public async Task<object> ListDrivers(bool includeInactive, CancellationToken ct)
    {
        var rows = db.Set<M03Driver>().AsNoTracking();
        if (!includeInactive) rows = rows.Where(x => x.IsActive);
        return await rows.OrderBy(x => x.Name).Take(1000).ToListAsync(ct);
    }

    public async Task<object> ListEquipment(bool includeInactive, CancellationToken ct)
    {
        var rows = db.Set<M03Equipment>().AsNoTracking();
        if (!includeInactive) rows = rows.Where(x => x.IsActive);
        return await rows.OrderBy(x => x.Name).Take(1000).ToListAsync(ct);
    }

    public async Task<FleetExpiryAlertDto[]> GetFleetExpiries(int? days, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var horizon = days is 7 or 15 or 30 ? days.Value : 30;
        return await ComputeFleetExpiryAlerts(db, today, horizon, ct);
    }

    public async Task<object> CheckDispatchEligibility(Guid vehicleId, CancellationToken ct)
    {
        var row = await db.Set<M03Vehicle>().AsNoTracking().SingleOrDefaultAsync(
            x => x.VehicleId == vehicleId, ct) ?? throw new KeyNotFoundException("Vehicle was not found.");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var expired = new[]
        {
            ("Insurance", row.InsuranceExpiresOn), ("PUC", row.PucExpiresOn), ("Fitness", row.FitnessExpiresOn)
        }.Where(x => x.Item2 is { } date && date < today).Select(x => x.Item1).ToArray();
        return new { vehicleId, eligible = row.IsActive && expired.Length == 0, expiredDocuments = expired };
    }

    public async Task<object> CheckDriverEligibility(Guid driverId, CancellationToken ct)
    {
        var row = await db.Set<M03Driver>().AsNoTracking().SingleOrDefaultAsync(
            x => x.DriverId == driverId, ct) ?? throw new KeyNotFoundException("Driver was not found.");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var expired = row.LicenceExpiresOn < today;
        return new
        {
            driverId,
            eligible = row.IsActive && !expired,
            documents = new[]
            {
                new { name = "Licence", expiresOn = row.LicenceExpiresOn, status = expired ? "Expired" : "Valid" }
            }
        };
    }

    public async Task<object> CheckEquipmentEligibility(Guid equipmentId, CancellationToken ct)
    {
        var row = await db.Set<M03Equipment>().AsNoTracking().SingleOrDefaultAsync(
            x => x.EquipmentId == equipmentId, ct) ?? throw new KeyNotFoundException("Equipment was not found.");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var expired = new[]
        {
            ("Insurance", row.InsuranceExpiresOn), ("Fitness", row.FitnessExpiresOn)
        }.Where(x => x.Item2 is { } date && date < today).Select(x => x.Item1).ToArray();
        return new { equipmentId, eligible = row.IsActive && expired.Length == 0, expiredDocuments = expired };
    }

    public async Task<object> ListUnits(bool includeInactive, CancellationToken ct)
    {
        var rows = db.Set<M03Unit>().AsNoTracking();
        if (!includeInactive) rows = rows.Where(x => x.IsActive);
        return await rows.OrderBy(x => x.UnitCode).ToListAsync(ct);
    }

    public async Task<object> ListConversions(bool includeInactive, CancellationToken ct)
    {
        var rows = db.Set<M03UnitConversion>().AsNoTracking();
        if (!includeInactive) rows = rows.Where(x => x.IsActive);
        return await rows.OrderBy(x => x.FromUnitCode).ThenBy(x => x.ToUnitCode).ToListAsync(ct);
    }

    public async Task<object> ListPaymentTerms(bool includeInactive, CancellationToken ct)
    {
        var rows = db.Set<M03PaymentTerm>().AsNoTracking();
        if (!includeInactive) rows = rows.Where(x => x.IsActive);
        return await rows.OrderBy(x => x.Name).ToListAsync(ct);
    }

    public async Task<object> ListChargeTypes(bool includeInactive, CancellationToken ct)
    {
        var rows = db.Set<M03ChargeType>().AsNoTracking();
        if (!includeInactive) rows = rows.Where(x => x.IsActive);
        return await rows.OrderBy(x => x.Name).ToListAsync(ct);
    }

    public async Task<object> ListOnboardingAccounts(CancellationToken ct)
    {
        var tenant = await onboarding.Current();
        var setup = OnboardingStore.Decode(tenant);
        var accounts = setup.Accounts.Select(x => new
        {
            x.Name, x.Kind, x.Upi, x.Ifsc,
            accountNumber = string.IsNullOrEmpty(x.AccountNumber) ? null :
                $"••••{x.AccountNumber[^Math.Min(4, x.AccountNumber.Length)..]}"
        });
        return new { tenant.Version, accounts };
    }

    internal static async Task<object[]> FindDuplicatesAsync(
        BerynxDbContext db, M03Party candidate, CancellationToken ct)
    {
        var query = db.Set<M03Party>().AsNoTracking().Where(x => x.IsActive && x.PartyId != candidate.PartyId &&
            ((!string.IsNullOrWhiteSpace(candidate.Gstin) && x.Gstin == candidate.Gstin) ||
             (!string.IsNullOrWhiteSpace(candidate.Pan) && x.Pan == candidate.Pan) ||
             (!string.IsNullOrWhiteSpace(candidate.City) && x.City != null &&
              x.City.ToLower() == candidate.City.ToLower() &&
              x.LegalName.ToLower() == candidate.LegalName.ToLower())));
        var rows = await query.OrderBy(x => x.LegalName).Take(50).ToListAsync(ct);
        return rows.Select(row => new
            {
                row.PartyId, row.LegalName, row.TradeName, row.Gstin, row.Pan, row.City,
                matchedBy = new[]
                {
                    !string.IsNullOrWhiteSpace(candidate.Gstin) && row.Gstin == candidate.Gstin ? "GSTIN" : null,
                    !string.IsNullOrWhiteSpace(candidate.Pan) && row.Pan == candidate.Pan ? "PAN" : null,
                    !string.IsNullOrWhiteSpace(candidate.City) && row.City?.Equals(candidate.City, StringComparison.OrdinalIgnoreCase) == true &&
                    row.LegalName.Equals(candidate.LegalName, StringComparison.OrdinalIgnoreCase) ? "NameAndCity" : null
                }.Where(x => x is not null).ToArray()
            })
            .Where(x => x.matchedBy.Length > 0)
            .Cast<object>()
            .ToArray();
    }

    internal static async Task<FleetExpiryAlertDto[]> ComputeFleetExpiryAlerts(
        BerynxDbContext db, DateOnly today, int horizon, CancellationToken ct)
    {
        var end = today.AddDays(horizon);
        var vehicles = await db.Set<M03Vehicle>().AsNoTracking().Where(x => x.IsActive).ToListAsync(ct);
        var drivers = await db.Set<M03Driver>().AsNoTracking().Where(x => x.IsActive).ToListAsync(ct);
        var equipment = await db.Set<M03Equipment>().AsNoTracking().Where(x => x.IsActive).ToListAsync(ct);
        return vehicles.SelectMany(v => new[]
            {
                new { Type = "Vehicle", Id = v.VehicleId, Name = v.RegistrationNumber, Document = "Insurance", Expires = v.InsuranceExpiresOn },
                new { Type = "Vehicle", Id = v.VehicleId, Name = v.RegistrationNumber, Document = "PUC", Expires = v.PucExpiresOn },
                new { Type = "Vehicle", Id = v.VehicleId, Name = v.RegistrationNumber, Document = "Fitness", Expires = v.FitnessExpiresOn }
            })
            .Concat(drivers.Select(d => new { Type = "Driver", Id = d.DriverId, Name = d.Name, Document = "Licence", Expires = (DateOnly?)d.LicenceExpiresOn }))
            .Concat(equipment.SelectMany(e => new[]
            {
                new { Type = "Equipment", Id = e.EquipmentId, Name = e.Name, Document = "Insurance", Expires = e.InsuranceExpiresOn },
                new { Type = "Equipment", Id = e.EquipmentId, Name = e.Name, Document = "Fitness", Expires = e.FitnessExpiresOn }
            }))
            .Where(x => x.Expires is { } expiry && expiry <= end)
            .Select(x => new FleetExpiryAlertDto(
                x.Type, x.Id, x.Name, x.Document, x.Expires!.Value,
                x.Expires.Value.DayNumber - today.DayNumber,
                x.Expires < today ? "Expired" :
                    x.Expires == today ? "Today" :
                    x.Expires <= today.AddDays(7) ? "7 days" :
                    x.Expires <= today.AddDays(15) ? "15 days" : "30 days"))
            .OrderBy(x => x.DaysRemaining)
            .ToArray();
    }

    private async Task<bool> HasBranchScope(
        M02User user, string permission, Guid? branchId, Guid? plantId, CancellationToken ct)
    {
        try
        {
            await masters.RequireBranch(user, permission, branchId, plantId, ct);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
