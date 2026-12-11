using System.Reflection;
using Berynx.Api.Accounting;
using Berynx.Api.Crm;
using Berynx.Api.Dashboard;
using Berynx.Api.Delivery;
using Berynx.Api.DeliveryChallans;
using Berynx.Api.Expenses;
using Berynx.Api.Gst;
using Berynx.Api.IdentityAccess;
using Berynx.Api.Invoicing;
using Berynx.Api.Masters;
using Berynx.Api.Onboarding;
using Berynx.Api.Procurement;
using Berynx.Api.Promotion;
using Berynx.Api.Quality;
using Berynx.Api.Documents;
using Berynx.Api.Quotations;
using Berynx.Api.Receivables;
using Berynx.Api.Reports;
using Berynx.Api.SalesOrders;
using Berynx.Application.Invoicing;
using Berynx.Domain.Invoicing;
using Berynx.Infrastructure.Persistence;
using NUnit.Framework;

namespace Berynx.UnitTests.Architecture;

[TestFixture]
public sealed class CleanArchitectureTests
{
    private static readonly Assembly DomainAssembly = typeof(M10Invoice).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(M10CreateDraftRequest).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(BerynxDbContext).Assembly;
    private static readonly Assembly ApiAssembly = typeof(InvoiceEndpoints).Assembly;

    [Test]
    public void Domain_must_not_reference_outer_layers_ef_core_or_aspnet()
    {
        var forbidden = new[]
        {
            "Berynx.Application",
            "Berynx.Infrastructure",
            "Berynx.Api",
            "Microsoft.EntityFrameworkCore",
            "Microsoft.AspNetCore",
            "Npgsql"
        };

        var referenced = DomainAssembly.GetReferencedAssemblies().Select(a => a.Name ?? "").ToArray();
        foreach (var prefix in forbidden)
        {
            Assert.That(
                referenced.Where(r => r.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)),
                Is.Empty,
                $"Berynx.Domain must not reference '{prefix}'.");
        }
    }

    [Test]
    public void Application_must_not_reference_infrastructure_api_ef_core_or_aspnet_http()
    {
        var forbidden = new[]
        {
            "Berynx.Infrastructure",
            "Berynx.Api",
            "Microsoft.EntityFrameworkCore",
            "Microsoft.AspNetCore.Http",
            "Npgsql"
        };

        var referenced = ApplicationAssembly.GetReferencedAssemblies().Select(a => a.Name ?? "").ToArray();
        foreach (var prefix in forbidden)
        {
            Assert.That(
                referenced.Where(r => r.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)),
                Is.Empty,
                $"Berynx.Application must not reference '{prefix}'.");
        }
    }

    [Test]
    public void Infrastructure_must_not_reference_api()
    {
        var referenced = InfrastructureAssembly.GetReferencedAssemblies().Select(a => a.Name ?? "").ToArray();
        Assert.That(referenced, Does.Not.Contain("Berynx.Api"));
    }

    [Test]
    public void Refactored_api_endpoint_classes_must_not_depend_on_DbContext()
    {
        var refactoredEndpointTypes = new[]
        {
            typeof(InvoiceEndpoints),
            typeof(InvoiceSettingsEndpoints),
            typeof(EInvoiceEndpoints),
            typeof(ReceiptEndpoints),
            typeof(CreditDebitNoteEndpoints),
            typeof(CollectionPromiseEndpoints),
            typeof(ChartOfAccountsEndpoints),
            typeof(LedgerMappingEndpoints),
            typeof(VoucherEndpoints),
            typeof(LedgerEndpoints),
            typeof(FinancialStatementEndpoints),
            typeof(PeriodControlEndpoints),
            typeof(SalesOrderEndpoints),
            typeof(DeliveryScheduleEndpoints),
            typeof(SalesOrderAmendmentEndpoints),
            typeof(SalesOrderSettingsEndpoints),
            typeof(PurchaseOrderEndpoints),
            typeof(GoodsReceiptEndpoints),
            typeof(ProcurementSettingsEndpoints),
            typeof(DispatchBoardEndpoints),
            typeof(DeliveryPourEndpoints),
            typeof(DeliveryTripEndpoints),
            typeof(DeliveryEvidenceEndpoints),
            typeof(DeliveryChallanEndpoints),
            typeof(AuthSessionEndpoints),
            typeof(PlatformTenantEndpoints),
            typeof(PlatformPlanEndpoints),
            typeof(PlatformSubscriptionEndpoints),
            typeof(TenantSetupEndpoints),
            typeof(OpeningBalanceEndpoints),
            typeof(AuthEndpoints),
            typeof(UserAccessEndpoints),
            typeof(RolePermissionEndpoints),
            typeof(ApprovalWorkflowEndpoints),
            typeof(DelegationAuditEndpoints),
            typeof(ProfileSessionEndpoints),
            typeof(IdentityAccessModuleEndpoints),
            typeof(PartyEndpoints),
            typeof(SiteContactEndpoints),
            typeof(CatalogTaxEndpoints),
            typeof(PricingEndpoints),
            typeof(FleetEndpoints),
            typeof(CommercialImportEndpoints),
            typeof(MastersModuleEndpoints),
            typeof(EnquiryEndpoints),
            typeof(AssignmentSlaEndpoints),
            typeof(CrmModuleEndpoints),
            typeof(QuotationEndpoints),
            typeof(PublicQuotationEndpoints),
            typeof(QuotationsModuleEndpoints),
            typeof(GstReturnEndpoints),
            typeof(GstModuleEndpoints),
            typeof(ExpenseEndpoints),
            typeof(ExpensesModuleEndpoints),
            typeof(DashboardEndpoints),
            typeof(DashboardModuleEndpoints),
            typeof(ReportsEndpoints),
            typeof(ReportsModuleEndpoints),
            typeof(PromotionCatalogueEndpoints),
            typeof(PromotionConsentEndpoints),
            typeof(CampaignEndpoints),
            typeof(PromotionModuleEndpoints),
            typeof(QualitySampleEndpoints),
            typeof(DisputeEndpoints),
            typeof(QualityModuleEndpoints),
            typeof(PlatformEndpoints),
            typeof(DocumentsModuleEndpoints)
        };

        foreach (var type in refactoredEndpointTypes)
        {
            var methods = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
            foreach (var method in methods)
            {
                var paramTypes = method.GetParameters().Select(p => p.ParameterType);
                Assert.That(
                    paramTypes,
                    Does.Not.Contain(typeof(BerynxDbContext)),
                    $"{type.Name}.{method.Name} must dispatch to Application handlers instead of injecting BerynxDbContext.");
            }
        }
    }
}
