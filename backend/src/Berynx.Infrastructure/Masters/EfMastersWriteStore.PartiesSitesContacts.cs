using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.RegularExpressions;
using Berynx.Application.Common;
using Berynx.Application.IdentityAccess;
using Berynx.Application.Masters;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Masters;
using Berynx.Domain.Masters.Policies;
using Berynx.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Masters;

public sealed partial class EfMastersWriteStore(
    BerynxDbContext db,
    IMasterService masters,
    IM02ApprovalEngine approvals,
    M03CreditEvaluationService creditEvaluation,
    IDataProtectionProvider dataProtection,
    OnboardingStore onboarding) : IMastersWriteStore
{
    public async Task<ApplicationResult> CreateParty(M02User user, PartyWrite request, CancellationToken ct)
    {
        ValidateParty(request);
        var (gstin, pan, stateCode) = MasterNormalizationPolicy.ResolvePartyTaxIdentity(
            request.Gstin, request.Pan, request.StateCode);
        var now = DateTimeOffset.UtcNow;
        var party = new M03Party
        {
            TenantId = user.TenantId,
            PartyId = Guid.NewGuid(),
            LegalName = request.LegalName.Trim(),
            TradeName = MasterNormalizationPolicy.Clean(request.TradeName),
            PartyType = request.PartyType,
            Gstin = MasterNormalizationPolicy.EmptyToNull(gstin),
            Pan = pan,
            CustomerCategory = MasterNormalizationPolicy.Clean(request.CustomerCategory),
            City = MasterNormalizationPolicy.Clean(request.City),
            StateCode = stateCode,
            BillingAddress = MasterNormalizationPolicy.Clean(request.BillingAddress),
            CustomerGroup = MasterNormalizationPolicy.Clean(request.CustomerGroup),
            SalespersonUserId = request.SalespersonUserId,
            TagsJson = MasterNormalizationPolicy.NormalizePartyTags(request.TagsJson),
            CreditLimit = request.CreditLimit,
            CreditDays = request.CreditDays,
            PaymentTermId = request.PaymentTermId,
            DefaultPriceListId = request.DefaultPriceListId,
            CreditPolicy = request.CreditPolicy,
            CreditStatus = request.CreditStatus,
            IsMsme = request.IsMsme,
            UdyamNumber = MasterNormalizationPolicy.Clean(request.UdyamNumber),
            TdsCategory = MasterNormalizationPolicy.Clean(request.TdsCategory),
            BillingMode = MasterNormalizationPolicy.Clean(request.BillingMode),
            CreatedAt = now,
            UpdatedAt = now
        };
        await ValidatePartyReferences(request, party.PartyId, ct);
        db.Add(party);
        foreach (var role in MasterNormalizationPolicy.NormalizeRoles(request.Roles))
            db.Add(new M03PartyRole { TenantId = user.TenantId, PartyId = party.PartyId, RoleCode = role });
        var duplicates = await EfMastersReadStore.FindDuplicatesAsync(db, party, ct);
        masters.Audit(user, "Create", "M03Party", party.PartyId, null, party);
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m03/parties/{party.PartyId}", new
        {
            party.PartyId,
            party.Version,
            duplicateWarnings = duplicates
        });
    }

    public async Task<object> UpdateParty(M02User user, Guid partyId, PartyWrite request, CancellationToken ct)
    {
        ValidateParty(request);
        var party = await db.Set<M03Party>().SingleOrDefaultAsync(x => x.PartyId == partyId, ct)
            ?? throw new KeyNotFoundException("Party was not found.");
        if (party.Version != request.Version)
            throw new DbUpdateConcurrencyException();
        await ValidatePartyReferences(request, partyId, ct);
        var before = new
        {
            party.LegalName, party.Gstin, party.Pan, party.CreditLimit, party.CreditDays,
            party.CreditPolicy, party.CreditStatus, party.BillingMode
        };
        party.LegalName = request.LegalName.Trim();
        party.TradeName = MasterNormalizationPolicy.Clean(request.TradeName);
        party.PartyType = request.PartyType;
        var (gstin, pan, stateCode) = MasterNormalizationPolicy.ResolvePartyTaxIdentity(
            request.Gstin, request.Pan, request.StateCode);
        party.Gstin = MasterNormalizationPolicy.EmptyToNull(gstin);
        party.Pan = pan;
        party.CustomerCategory = MasterNormalizationPolicy.Clean(request.CustomerCategory);
        party.City = MasterNormalizationPolicy.Clean(request.City);
        party.StateCode = stateCode;
        party.BillingAddress = MasterNormalizationPolicy.Clean(request.BillingAddress);
        party.CustomerGroup = MasterNormalizationPolicy.Clean(request.CustomerGroup);
        party.SalespersonUserId = request.SalespersonUserId;
        party.TagsJson = MasterNormalizationPolicy.NormalizePartyTags(request.TagsJson);
        party.CreditLimit = request.CreditLimit;
        party.CreditDays = request.CreditDays;
        party.PaymentTermId = request.PaymentTermId;
        party.DefaultPriceListId = request.DefaultPriceListId;
        party.CreditPolicy = request.CreditPolicy;
        party.CreditStatus = request.CreditStatus;
        party.IsMsme = request.IsMsme;
        party.UdyamNumber = MasterNormalizationPolicy.Clean(request.UdyamNumber);
        party.TdsCategory = MasterNormalizationPolicy.Clean(request.TdsCategory);
        party.BillingMode = MasterNormalizationPolicy.Clean(request.BillingMode);
        party.Version++;
        party.UpdatedAt = DateTimeOffset.UtcNow;
        await ReplacePartyRoles(user, partyId, request.Roles, ct);
        masters.Audit(user, "Update", "M03Party", partyId, before, party);
        await db.SaveChangesAsync(ct);
        return new { party.PartyId, party.Version };
    }

    public async Task DeactivateParty(M02User user, Guid partyId, long version, CancellationToken ct)
    {
        var party = await db.Set<M03Party>().SingleOrDefaultAsync(x => x.PartyId == partyId, ct)
            ?? throw new KeyNotFoundException("Party was not found.");
        if (party.Version != version) throw new DbUpdateConcurrencyException();
        party.IsActive = false;
        party.Version++;
        party.UpdatedAt = DateTimeOffset.UtcNow;
        masters.Audit(user, "Deactivate", "M03Party", partyId, new { party.IsActive }, new { isActive = false });
        await db.SaveChangesAsync(ct);
    }

    public async Task<object> MergeParty(M02User user, Guid partyId, MergePartyWrite request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Length > 500 || request.SurvivorPartyId == partyId)
            throw new ValidationException("Choose a different survivor and provide a merge reason.");
        var source = await db.Set<M03Party>().SingleOrDefaultAsync(x => x.PartyId == partyId, ct)
            ?? throw new KeyNotFoundException("Duplicate party was not found.");
        var survivor = await db.Set<M03Party>().SingleOrDefaultAsync(x => x.PartyId == request.SurvivorPartyId && x.IsActive, ct)
            ?? throw new KeyNotFoundException("Surviving party was not found.");
        if (source.Version != request.SourceVersion || survivor.Version != request.SurvivorVersion)
            throw new DbUpdateConcurrencyException();
        if (!source.IsActive) throw new ValidationException("Only an active duplicate can be merged.");
        var before = new { source.PartyId, source.LegalName, source.Gstin, source.Pan, survivorPartyId = survivor.PartyId };
        var sourceRoles = await db.Set<M03PartyRole>().Where(x => x.PartyId == partyId).ToListAsync(ct);
        foreach (var role in sourceRoles)
        {
            if (!await db.Set<M03PartyRole>().AnyAsync(x => x.PartyId == survivor.PartyId && x.RoleCode == role.RoleCode, ct))
                db.Add(new M03PartyRole { TenantId = user.TenantId, PartyId = survivor.PartyId, RoleCode = role.RoleCode });
        }
        foreach (var site in await db.Set<M03Site>().Where(x => x.CustomerPartyId == partyId).ToListAsync(ct))
            site.CustomerPartyId = survivor.PartyId;
        foreach (var contact in await db.Set<M03Contact>().Where(x => x.PartyId == partyId).ToListAsync(ct))
            contact.PartyId = survivor.PartyId;
        foreach (var plant in await db.Set<M03Plant>().Where(x => x.SupplierPartyId == partyId).ToListAsync(ct))
            plant.SupplierPartyId = survivor.PartyId;
        foreach (var bank in await db.Set<M03PartyBankAccount>().Where(x => x.PartyId == partyId).ToListAsync(ct))
            bank.PartyId = survivor.PartyId;
        foreach (var priceList in await db.Set<M03PriceList>().Where(x => x.CustomerPartyId == partyId).ToListAsync(ct))
        {
            if (await db.Set<M03PriceList>().AnyAsync(x => x.PriceListId != priceList.PriceListId &&
                    x.CustomerPartyId == survivor.PartyId && x.IsActive &&
                    x.ValidFrom <= (priceList.ValidTo ?? DateOnly.MaxValue) &&
                    (x.ValidTo == null || x.ValidTo >= priceList.ValidFrom), ct))
                throw new ValidationException("Merge blocked because customer price lists would conflict.");
            priceList.CustomerPartyId = survivor.PartyId;
        }
        source.IsActive = false;
        source.CreditStatus = "Merged";
        source.Version++;
        source.UpdatedAt = DateTimeOffset.UtcNow;
        survivor.Version++;
        survivor.UpdatedAt = DateTimeOffset.UtcNow;
        db.Add(new M03PartyMerge
        {
            TenantId = user.TenantId,
            MergeId = Guid.NewGuid(),
            SourcePartyId = partyId,
            SurvivorPartyId = survivor.PartyId,
            Reason = request.Reason.Trim(),
            MergedBy = user.UserId.ToString(),
            MergedAt = DateTimeOffset.UtcNow
        });
        masters.Audit(user, "Merge", "M03Party", partyId, before,
            new { survivor.PartyId, request.Reason }, request.Reason);
        await db.SaveChangesAsync(ct);
        return new { sourcePartyId = partyId, survivorPartyId = survivor.PartyId };
    }

    public async Task<ApplicationResult> RequestCreditOverride(
        M02User user, Guid partyId, CreditOverrideWrite request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Length > 500 || request.Amount < 0)
            throw new ValidationException("Enter a reason and a non-negative amount.");
        var party = await db.Set<M03Party>().SingleOrDefaultAsync(
            x => x.PartyId == partyId && x.IsActive, ct)
            ?? throw new KeyNotFoundException("Customer was not found.");
        if (!await db.Set<M03PartyRole>().AnyAsync(
                x => x.PartyId == partyId && x.RoleCode == "Customer", ct))
            throw new KeyNotFoundException("Customer was not found.");
        var assessment = await creditEvaluation.Evaluate(
            partyId, request.Amount, hasOverridePermission: true, ct);
        var (facts, decision) = (assessment.Facts, assessment.Decision);
        if (!facts.Available)
            return ApplicationResult.Conflict(new
            {
                detail = "A credit override cannot be requested until actual transaction-backed exposure is available."
            });
        if (decision.Status is not ("Blocked" or "ApprovalRequired"))
            throw new ValidationException("The current credit evaluation does not require an override.");
        var snapshot = JsonSerializer.SerializeToElement(new
        {
            party.PartyId, party.LegalName, party.CreditStatus, party.CreditLimit,
            requestedAmount = request.Amount, request.MarginPercent, request.Reason,
            facts, decision
        });
        var approvalId = await approvals.Submit(new ApprovalSubmission(
            "M03CreditOverride", Guid.NewGuid(), null, null, user.UserId, request.Amount, null,
            request.MarginPercent, party.CreditStatus, snapshot), ct);
        masters.Audit(user, "CreditOverrideRequested", "M03Party", partyId,
            new { party.CreditStatus, party.CreditLimit },
            new { request.Amount, request.MarginPercent, approvalId, request.Reason }, request.Reason);
        await db.SaveChangesAsync(ct);
        return approvalId is null
            ? ApplicationResult.Conflict(new { detail = "No active M02 credit-override approval rule is configured; the override was not approved." })
            : ApplicationResult.Accepted($"/api/v1/m02/approvals/{approvalId}", new { approvalRequestId = approvalId });
    }

    public async Task<ApplicationResult> CreatePartyBankAccount(
        M02User user, Guid tenantId, PartyBankAccountWrite request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.AccountHolder) || request.AccountHolder.Length > 200 ||
            string.IsNullOrWhiteSpace(request.AccountNumber) || request.AccountNumber.Length > 64 ||
            request.AccountNumber.Contains('•') || request.AccountNumber.Contains('*') ||
            !Regex.IsMatch(request.Ifsc.Trim().ToUpperInvariant(), "^[A-Z]{4}0[A-Z0-9]{6}$"))
            throw new ValidationException("Enter account holder, account number and valid IFSC.");
        if (!await db.Set<M03Party>().AnyAsync(x => x.PartyId == request.PartyId && x.IsActive, ct))
            throw new KeyNotFoundException("Party was not found.");
        var protector = dataProtection.CreateProtector($"Berynx.M03.PartyBank.{tenantId}");
        var row = new M03PartyBankAccount
        {
            TenantId = user.TenantId,
            BankAccountId = Guid.NewGuid(),
            PartyId = request.PartyId,
            AccountHolder = request.AccountHolder.Trim(),
            AccountNumberProtected = protector.Protect(request.AccountNumber.Trim()),
            Ifsc = request.Ifsc.Trim().ToUpperInvariant(),
            BankName = MasterNormalizationPolicy.Clean(request.BankName),
            IsPrimary = request.IsPrimary
        };
        if (row.IsPrimary)
        {
            foreach (var existing in await db.Set<M03PartyBankAccount>()
                         .Where(x => x.PartyId == request.PartyId && x.IsPrimary && x.IsActive).ToListAsync(ct))
            {
                existing.IsPrimary = false;
                existing.Version++;
                masters.Audit(user, "PrimaryAccountChanged", "M03PartyBankAccount", existing.BankAccountId,
                    new { isPrimary = true }, new { isPrimary = false, existing.Version });
            }
        }
        db.Add(row);
        masters.Audit(user, "Create", "M03PartyBankAccount", row.BankAccountId, null,
            new { row.PartyId, row.AccountHolder, row.Ifsc, row.BankName, row.IsPrimary, accountNumber = "redacted" });
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m03/parties/{request.PartyId}/bank-accounts",
            new
            {
                row.BankAccountId,
                row.AccountHolder,
                row.Ifsc,
                row.BankName,
                row.IsPrimary,
                maskedAccountNumber = MasterNormalizationPolicy.Mask(request.AccountNumber)
            });
    }

    public async Task<object> UpdatePartyBankAccount(
        M02User user, Guid tenantId, Guid bankAccountId, PartyBankAccountUpdate request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.AccountHolder) || request.AccountHolder.Length > 200 ||
            !Regex.IsMatch(request.Ifsc.Trim().ToUpperInvariant(), "^[A-Z]{4}0[A-Z0-9]{6}$"))
            throw new ValidationException("Enter an account holder and valid IFSC.");

        var row = await db.Set<M03PartyBankAccount>()
            .SingleOrDefaultAsync(x => x.BankAccountId == bankAccountId && x.IsActive, ct)
            ?? throw new KeyNotFoundException("Party bank account was not found.");
        if (row.Version != request.Version)
            throw new DbUpdateConcurrencyException();

        var replacingAccountNumber = !string.IsNullOrWhiteSpace(request.AccountNumber);
        if (replacingAccountNumber && (request.AccountNumber!.Length > 64 ||
            request.AccountNumber.Contains('•') || request.AccountNumber.Contains('*')))
            throw new ValidationException("Enter a new unmasked account number; masked display values cannot be saved.");

        var before = new
        {
            row.AccountHolder, row.Ifsc, row.BankName, row.IsPrimary,
            accountNumber = "redacted", row.Version
        };
        if (request.IsPrimary)
        {
            foreach (var existing in await db.Set<M03PartyBankAccount>()
                         .Where(x => x.PartyId == row.PartyId && x.BankAccountId != bankAccountId &&
                             x.IsPrimary && x.IsActive).ToListAsync(ct))
            {
                existing.IsPrimary = false;
                existing.Version++;
                masters.Audit(user, "PrimaryAccountChanged", "M03PartyBankAccount", existing.BankAccountId,
                    new { isPrimary = true }, new { isPrimary = false, existing.Version });
            }
        }
        row.AccountHolder = request.AccountHolder.Trim();
        row.Ifsc = request.Ifsc.Trim().ToUpperInvariant();
        row.BankName = MasterNormalizationPolicy.Clean(request.BankName);
        row.IsPrimary = request.IsPrimary;
        if (replacingAccountNumber)
        {
            var protector = dataProtection.CreateProtector($"Berynx.M03.PartyBank.{tenantId}");
            row.AccountNumberProtected = protector.Protect(request.AccountNumber!.Trim());
        }
        row.Version++;
        masters.Audit(user, "Update", "M03PartyBankAccount", bankAccountId, before,
            new
            {
                row.AccountHolder, row.Ifsc, row.BankName, row.IsPrimary,
                accountNumber = replacingAccountNumber ? "replaced and redacted" : "unchanged",
                row.Version
            });
        await db.SaveChangesAsync(ct);
        return new
        {
            row.BankAccountId, row.PartyId, row.AccountHolder, row.Ifsc, row.BankName,
            row.IsPrimary, row.Version
        };
    }

    public async Task DeactivatePartyBankAccount(
        M02User user, Guid bankAccountId, long version, CancellationToken ct)
    {
        var row = await db.Set<M03PartyBankAccount>().SingleOrDefaultAsync(x => x.BankAccountId == bankAccountId, ct)
            ?? throw new KeyNotFoundException("Party bank account was not found.");
        if (row.Version != version) throw new DbUpdateConcurrencyException();
        row.IsActive = false;
        row.Version++;
        masters.Audit(user, "Deactivate", "M03PartyBankAccount", bankAccountId,
            new { row.IsActive, row.AccountHolder, row.Ifsc }, new { isActive = false, row.AccountHolder, row.Ifsc });
        await db.SaveChangesAsync(ct);
    }

    public async Task<ApplicationResult> CreateSite(M02User user, SiteWrite request, CancellationToken ct)
    {
        ValidateSite(request);
        if (!await db.Set<M03Party>().AnyAsync(x => x.PartyId == request.CustomerPartyId && x.IsActive, ct) ||
            !await db.Set<M03PartyRole>().AnyAsync(
                x => x.PartyId == request.CustomerPartyId && x.RoleCode == "Customer", ct))
            throw new ValidationException("Select an active customer.");
        var (siteGstin, stateCode) = MasterNormalizationPolicy.ResolveStateFromGstin(request.Gstin, request.StateCode);
        var site = new M03Site
        {
            TenantId = user.TenantId,
            SiteId = Guid.NewGuid(),
            CustomerPartyId = request.CustomerPartyId,
            BranchId = request.BranchId,
            Name = request.Name.Trim(),
            Address = request.Address.Trim(),
            City = request.City.Trim(),
            StateCode = stateCode,
            Gstin = MasterNormalizationPolicy.EmptyToNull(siteGstin),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            DefaultPlantId = request.DefaultPlantId,
            AccessNotes = request.AccessNotes.Trim(),
            Status = "Active",
            UpdatedAt = DateTimeOffset.UtcNow
        };
        db.Add(site);
        masters.Audit(user, "Create", "M03Site", site.SiteId, null, site);
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m03/sites/{site.SiteId}", site);
    }

    public async Task<object> UpdateSite(M02User user, Guid siteId, SiteWrite request, CancellationToken ct)
    {
        var site = await db.Set<M03Site>().SingleOrDefaultAsync(x => x.SiteId == siteId, ct)
            ?? throw new KeyNotFoundException("Site was not found.");
        await masters.RequireBranch(user, "masters.edit", site.BranchId, site.DefaultPlantId, ct);
        await masters.RequireBranch(user, "masters.edit", request.BranchId, request.DefaultPlantId, ct);
        ValidateSite(request);
        if (site.Version != request.Version) throw new DbUpdateConcurrencyException();
        if (!await db.Set<M03Party>().AnyAsync(x => x.PartyId == request.CustomerPartyId && x.IsActive, ct) ||
            !await db.Set<M03PartyRole>().AnyAsync(
                x => x.PartyId == request.CustomerPartyId && x.RoleCode == "Customer", ct))
            throw new ValidationException("Select an active customer.");
        var (siteGstin, stateCode) = MasterNormalizationPolicy.ResolveStateFromGstin(request.Gstin, request.StateCode);
        var before = new { site.Name, site.Address, site.StateCode, site.Gstin, site.Status };
        site.CustomerPartyId = request.CustomerPartyId;
        site.BranchId = request.BranchId;
        site.Name = request.Name.Trim();
        site.Address = request.Address.Trim();
        site.City = request.City.Trim();
        site.StateCode = stateCode;
        site.Gstin = MasterNormalizationPolicy.EmptyToNull(siteGstin);
        site.Latitude = request.Latitude;
        site.Longitude = request.Longitude;
        site.DefaultPlantId = request.DefaultPlantId;
        site.AccessNotes = request.AccessNotes.Trim();
        site.Status = request.Status;
        site.Version++;
        site.UpdatedAt = DateTimeOffset.UtcNow;
        masters.Audit(user, "Update", "M03Site", siteId, before, site);
        await db.SaveChangesAsync(ct);
        return site;
    }

    public async Task DeactivateSite(M02User user, Guid siteId, long version, CancellationToken ct)
    {
        var site = await db.Set<M03Site>().SingleOrDefaultAsync(x => x.SiteId == siteId, ct)
            ?? throw new KeyNotFoundException("Site was not found.");
        await masters.RequireBranch(user, "masters.deactivate", site.BranchId, site.DefaultPlantId, ct);
        if (site.Version != version) throw new DbUpdateConcurrencyException();
        site.Status = "Inactive";
        site.Version++;
        masters.Audit(user, "Deactivate", "M03Site", siteId, new { site.Status }, new { status = "Inactive" });
        await db.SaveChangesAsync(ct);
    }

    public async Task<ApplicationResult> CreateContact(M02User user, ContactWrite request, CancellationToken ct)
    {
        await ValidateNewContact(request, ct);
        var mobile = MasterNormalizationPolicy.NormalizeMobile(request.Mobile);
        var duplicateMobileParties = await db.Set<M03Contact>().Where(x =>
                x.IsActive && x.Mobile == mobile && mobile != null)
            .Select(x => new { x.PartyId, x.Name, x.Mobile }).Distinct().ToListAsync(ct);
        var contact = AddContact(user, request, "Create");
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m03/contacts/{contact.ContactId}", new
        {
            contact.ContactId,
            contact.PartyId,
            duplicateWarnings = duplicateMobileParties
        });
    }

    private async Task ValidateNewContact(ContactWrite request, CancellationToken ct)
    {
        ValidateContact(request);
        if (!await db.Set<M03Party>().AnyAsync(x => x.PartyId == request.PartyId && x.IsActive, ct))
            throw new ValidationException("Select an active party.");
        if (request.SiteId is not null && !await db.Set<M03Site>().AnyAsync(x =>
                x.SiteId == request.SiteId && x.CustomerPartyId == request.PartyId && x.Status == "Active", ct))
            throw new ValidationException("Select an active site belonging to the selected party.");
    }

    private M03Contact AddContact(M02User user, ContactWrite request, string action)
    {
        var contact = new M03Contact
        {
            TenantId = user.TenantId,
            ContactId = Guid.NewGuid(),
            PartyId = request.PartyId,
            SiteId = request.SiteId,
            Name = request.Name.Trim(),
            Role = request.Role.Trim(),
            Email = MasterNormalizationPolicy.Clean(request.Email),
            Mobile = MasterNormalizationPolicy.NormalizeMobile(request.Mobile),
            EmailConsent = request.EmailConsent,
            SmsConsent = request.SmsConsent,
            WhatsAppConsent = request.WhatsAppConsent,
            ConsentSource = MasterNormalizationPolicy.Clean(request.ConsentSource),
            ConsentUpdatedAt = DateTimeOffset.UtcNow,
            Version = 1
        };
        db.Add(contact);
        masters.Audit(user, action, "M03Contact", contact.ContactId, null, contact);
        return contact;
    }

    public async Task<object> UpdateContact(M02User user, Guid contactId, ContactWrite request, CancellationToken ct)
    {
        ValidateContact(request);
        var contact = await db.Set<M03Contact>().SingleOrDefaultAsync(x => x.ContactId == contactId, ct)
            ?? throw new KeyNotFoundException("Contact was not found.");
        if (contact.Version != request.Version) throw new DbUpdateConcurrencyException();
        if (!await db.Set<M03Party>().AnyAsync(x => x.PartyId == request.PartyId && x.IsActive, ct))
            throw new ValidationException("Select an active party.");
        if (request.SiteId is not null && !await db.Set<M03Site>().AnyAsync(x =>
                x.SiteId == request.SiteId && x.CustomerPartyId == request.PartyId && x.Status == "Active", ct))
            throw new ValidationException("Select an active site belonging to the selected party.");
        var before = new
        {
            contact.Name, contact.Role, contact.Email, contact.Mobile,
            contact.EmailConsent, contact.SmsConsent, contact.WhatsAppConsent
        };
        contact.PartyId = request.PartyId;
        contact.SiteId = request.SiteId;
        contact.Name = request.Name.Trim();
        contact.Role = request.Role.Trim();
        contact.Email = MasterNormalizationPolicy.Clean(request.Email);
        contact.Mobile = MasterNormalizationPolicy.NormalizeMobile(request.Mobile);
        contact.EmailConsent = request.EmailConsent;
        contact.SmsConsent = request.SmsConsent;
        contact.WhatsAppConsent = request.WhatsAppConsent;
        contact.ConsentSource = MasterNormalizationPolicy.Clean(request.ConsentSource);
        contact.ConsentUpdatedAt = DateTimeOffset.UtcNow;
        contact.Version++;
        masters.Audit(user, "Update", "M03Contact", contactId, before, contact);
        await db.SaveChangesAsync(ct);
        return contact;
    }

    public async Task DeactivateContact(M02User user, Guid contactId, long version, CancellationToken ct)
    {
        await StageContactDeactivation(user, contactId, version, "Deactivate", ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task StageContactDeactivation(M02User user, Guid contactId, long version, string action, CancellationToken ct)
    {
        var contact = await db.Set<M03Contact>().SingleOrDefaultAsync(x => x.ContactId == contactId, ct)
            ?? throw new KeyNotFoundException("Contact was not found.");
        if (contact.Version != version) throw new DbUpdateConcurrencyException();
        contact.IsActive = false;
        contact.Version++;
        masters.Audit(user, action, "M03Contact", contactId, new { isActive = true }, new { isActive = false });
    }

    private static void ValidateParty(PartyWrite request)
    {
        if (string.IsNullOrWhiteSpace(request.LegalName) || request.LegalName.Length > 200 ||
            request.PartyType is not ("Business" or "Individual" or "Institution") ||
            request.CreditLimit < 0 || request.CreditDays is < 0 or > 3650 ||
            request.CreditPolicy is not ("Warn" or "SoftBlock" or "HardBlock") ||
            request.CreditStatus is not ("Active" or "OnHold" or "Blocked") ||
            request.Roles is null || request.Roles.Length == 0)
            throw new ValidationException("Check the party name, type, credit policy and at least one party role.");
        _ = MasterNormalizationPolicy.NormalizeRoles(request.Roles);
        if (!string.IsNullOrWhiteSpace(request.BillingMode) &&
            (!M10Rules.IsValidBillingMode(request.BillingMode) ||
             !MasterNormalizationPolicy.NormalizeRoles(request.Roles).Contains("Customer", StringComparer.Ordinal)))
            throw new ValidationException("Billing mode must be a supported value and can only be set for a customer.");
        _ = MasterNormalizationPolicy.NormalizePartyTags(request.TagsJson);
    }

    private async Task ReplacePartyRoles(M02User user, Guid partyId, string[] requested, CancellationToken ct)
    {
        var roles = MasterNormalizationPolicy.NormalizeRoles(requested);
        var existing = await db.Set<M03PartyRole>().Where(x => x.PartyId == partyId).ToListAsync(ct);
        if (existing.Any(x => x.RoleCode == "Customer" && !roles.Contains("Customer")) &&
            await db.Set<M03Site>().AnyAsync(x => x.CustomerPartyId == partyId, ct))
            throw new ValidationException("A party with customer sites must retain its Customer role.");
        if (existing.Any(x => x.RoleCode == "Supplier" && !roles.Contains("Supplier")) &&
            await db.Set<M03Plant>().AnyAsync(x => x.SupplierPartyId == partyId, ct))
            throw new ValidationException("A party with supplier plants must retain its Supplier role.");
        db.RemoveRange(existing.Where(x => !roles.Contains(x.RoleCode)));
        foreach (var role in roles.Where(role => existing.All(x => x.RoleCode != role)))
            db.Add(new M03PartyRole { TenantId = user.TenantId, PartyId = partyId, RoleCode = role });
    }

    private async Task ValidatePartyReferences(PartyWrite request, Guid partyId, CancellationToken ct)
    {
        if (request.PaymentTermId is { } termId &&
            !await db.Set<M03PaymentTerm>().AnyAsync(x => x.PaymentTermId == termId && x.IsActive, ct))
            throw new ValidationException("Select an active payment term.");
        if (request.DefaultPriceListId is { } priceListId &&
            !await db.Set<M03PriceList>().AnyAsync(x => x.PriceListId == priceListId && x.IsActive &&
                (x.CustomerPartyId == partyId || x.CustomerPartyId == null), ct))
            throw new ValidationException("Select an active price list for this customer.");
        if (request.SalespersonUserId is { } salespersonId &&
            !await db.Set<M02User>().AnyAsync(x => x.UserId == salespersonId && x.Status == "Active", ct))
            throw new ValidationException("Select an active salesperson in this tenant.");
    }

    private static void ValidateSite(SiteWrite request)
    {
        if (request.CustomerPartyId == Guid.Empty || string.IsNullOrWhiteSpace(request.Name) ||
            request.Name.Length > 160 || string.IsNullOrWhiteSpace(request.Address) ||
            request.Address.Length > 500 || string.IsNullOrWhiteSpace(request.City) ||
            request.City.Length > 100 ||
            (string.IsNullOrWhiteSpace(request.StateCode) && string.IsNullOrWhiteSpace(request.Gstin)) ||
            (request.Latitude is < -90 or > 90) || (request.Longitude is < -180 or > 180) ||
            request.Status is not ("Active" or "Inactive" or "OnHold"))
            throw new ValidationException("Check customer site identity, address, state, geo coordinates and status.");
    }

    private static void ValidateContact(ContactWrite request)
    {
        if (request.PartyId == Guid.Empty || string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 150 ||
            string.IsNullOrWhiteSpace(request.Role) || request.Role.Length > 80)
            throw new ValidationException("Contact name, role and party are required.");
        if (MasterNormalizationPolicy.Clean(request.Email) is null && MasterNormalizationPolicy.Clean(request.Mobile) is null)
            throw new ValidationException("Provide an email address or mobile number.");
        MasterNormalizationPolicy.ValidateContactEmail(request.Email);
        _ = MasterNormalizationPolicy.NormalizeMobile(request.Mobile);
        if ((request.EmailConsent || request.SmsConsent || request.WhatsAppConsent) &&
            string.IsNullOrWhiteSpace(request.ConsentSource))
            throw new ValidationException("A recorded communication consent requires its source.");
    }
}
