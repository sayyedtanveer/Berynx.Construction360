using System.Linq.Expressions;
using Berynx.Domain.Onboarding;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Berynx.Domain.Crm;
using Berynx.Domain.Quotations;
using Berynx.Domain.SalesOrders;
using Berynx.Domain.Procurement;
using Berynx.Domain.Delivery;
using Berynx.Domain.DeliveryChallans;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Receivables;
using Berynx.Domain.Accounting;
using Berynx.Domain.Gst;
using Berynx.Domain.Expenses;
using Berynx.Domain.Reports;
using Berynx.Domain.Documents;
using Berynx.Domain.Promotion;
using Berynx.Domain.Quality;
using Berynx.Application.Tenancy;
using Berynx.Domain.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Persistence;

public sealed class BerynxDbContext(
    DbContextOptions<BerynxDbContext> options,
    ICurrentTenantContext currentTenant) : IdentityUserContext<M02IdentityUser, Guid>(options)
{
    private Guid CurrentTenantId => currentTenant.TenantId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.IdentityUserConfiguration());
        modelBuilder.Entity<IdentityUserClaim<Guid>>().ToTable("m02_identity_user_claim");
        modelBuilder.Entity<IdentityUserLogin<Guid>>().ToTable("m02_identity_user_login");
        modelBuilder.Entity<IdentityUserToken<Guid>>().ToTable("m02_identity_user_token");
        modelBuilder.ApplyConfiguration(new Configurations.Onboarding.TenantConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Onboarding.PlatformPlanConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Onboarding.PlatformModuleConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Onboarding.PlatformPlanModuleConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Onboarding.TenantSubscriptionConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Onboarding.TenantModuleEntitlementConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Onboarding.SaaSLicenseAuditEventConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Onboarding.TenantApiUsageConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Onboarding.OpeningItemConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Onboarding.SetupEventConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.UserConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.RoleConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.RolePermissionConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.UserRoleConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.ApprovalRuleConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.ApprovalLevelConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.ApprovalRequestConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.ApprovalDecisionConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.ApprovalTaskAssignmentConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.DelegationConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.AuditEventConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.NotificationConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.ProviderSessionConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.AuthSessionConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.RefreshTokenConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.AuthChallengeConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.PermissionCatalogConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.SystemRoleTemplateConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.IdentityAccess.SystemRolePermissionConfiguration());

        modelBuilder.ApplyConfiguration(new Configurations.Masters.PartyConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.PartyRoleConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.PartyBankAccountConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.PartyMergeConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.SiteConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.ContactConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.PlantConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.ProductConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.TaxRateConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.CategoryTaxOverrideConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.UnitConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.UnitConversionConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.PriceListConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.PriceListLineConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.RmcRateCardConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.VehicleConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.DriverConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.EquipmentConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.PaymentTermConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.ChargeTypeConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.ImportBatchConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Masters.ImportRowErrorConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Crm.EnquiryConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Crm.EnquiryLineConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Crm.EnquiryActivityConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Crm.FollowUpConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Crm.AssignmentAuditConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Crm.NumberCounterConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Crm.AssignmentCursorConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Crm.AssignmentRuleConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Crm.SlaAlertConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Quotations.QuotationConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Quotations.QuotationLineConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Quotations.QuotationChargeConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Quotations.QuotationLinkConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Quotations.QuotationActivityConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.SalesOrders.SalesOrderConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.SalesOrders.SalesOrderLineConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.SalesOrders.SalesOrderChargeConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.SalesOrders.QuotationAllocationConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.SalesOrders.QuotationChargeAllocationConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.SalesOrders.DeliveryScheduleConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.SalesOrders.SalesOrderAmendmentConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.SalesOrders.SalesOrderActivityConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.SalesOrders.SalesOrderLinkedDocumentConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Procurement.PurchaseOrderConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Procurement.SupplierOfferConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Procurement.PurchaseOrderLineConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Procurement.PurchaseOrderChargeConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Procurement.GoodsReceiptConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Procurement.GoodsReceiptLineConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Procurement.SupplierInvoiceConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Procurement.SupplierInvoiceLineConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Procurement.SupplierPaymentConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Procurement.SupplierPaymentAllocationConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Procurement.ProcurementActivityConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Procurement.ProcurementNumberCounterConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Delivery.PourConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Delivery.TripConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Documents.DocumentConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Documents.DocumentEventConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Documents.ImportBatchConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Delivery.TripEventConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Delivery.DriverActionConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Delivery.ReceiverChallengeConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.DeliveryChallans.DeliveryChallanConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.DeliveryChallans.ChallanRevisionConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.DeliveryChallans.ChallanEventConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.DeliveryChallans.ChallanNumberCounterConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Invoicing.InvoiceConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Invoicing.InvoiceLineConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Invoicing.InvoiceChallanConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Invoicing.InvoiceChargeConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Invoicing.InvoiceEventConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Receivables.ReceiptConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Receivables.ReceiptAllocationConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Receivables.PromiseToPayConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Receivables.ReceivableEventConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Receivables.NoteConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Receivables.NoteEventConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Accounting.LedgerMappingConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Accounting.LedgerMappingEventConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Accounting.VoucherConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Accounting.VoucherLineConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Accounting.FinancialPeriodConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Accounting.VoucherNumberCounterConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Accounting.VoucherEventConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Accounting.PeriodEventConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Gst.GstPeriodConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Gst.ExceptionReviewConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Expenses.ExpenseCategoryConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Expenses.ExpenseConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Expenses.ExpenseEventConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Reports.ExportLogConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Quality.QualityCriteriaConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Quality.QualitySampleConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Quality.QualityTestConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Quality.DisputeConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Quality.DisputeInvoiceConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Quality.DisputeEvidenceConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Quality.QualityEventConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Promotion.CatalogueItemConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Promotion.ConsentRecordConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Promotion.PromotionEventConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Promotion.CampaignConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Promotion.CampaignRecipientConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.Promotion.MessageTemplateConfiguration());

        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(entityType =>
                         typeof(ITenantOwned).IsAssignableFrom(entityType.ClrType)))
        {
            var entity = Expression.Parameter(entityType.ClrType, "entity");
            var entityTenant = Expression.Property(
                entity,
                nameof(ITenantOwned.TenantId));
            var currentTenantId = Expression.Property(
                Expression.Constant(this),
                nameof(CurrentTenantId));
            var tenantFilter = Expression.Lambda(
                Expression.Equal(entityTenant, currentTenantId),
                entity);

            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(tenantFilter);
        }
    }

    public override int SaveChanges()
    {
        return SaveChanges(acceptAllChangesOnSuccess: true);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceTenantBoundary();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        return SaveChangesAsync(
            acceptAllChangesOnSuccess: true,
            cancellationToken);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        EnforceTenantBoundary();
        return base.SaveChangesAsync(
            acceptAllChangesOnSuccess,
            cancellationToken);
    }

    private void EnforceTenantBoundary()
    {
        var tenantEntries = ChangeTracker.Entries<ITenantOwned>().ToArray();
        if (tenantEntries.Length == 0)
        {
            return;
        }

        var tenantId = currentTenant.TenantId;
        foreach (var entry in tenantEntries)
        {
            if (entry.State == EntityState.Added && entry.Entity.TenantId == Guid.Empty)
            {
                entry.Entity.TenantId = tenantId;
            }

            if (entry.Entity.TenantId != tenantId)
            {
                throw new UnauthorizedAccessException(
                    "A tenant-owned entity cannot be saved outside the authenticated tenant scope.");
            }
        }
    }
}
