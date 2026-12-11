# Phase 1 Architecture Refactor Checkpoint (Clean Architecture + DDD + CQRS + SOLID)

## Architecture Rules & Exceptions
- **Minimal APIs preserved:** No MVC controllers; endpoints dispatch to Application CQRS handlers and map `ApplicationResult` via `ApplicationResultHttpMapper`.
- **EF Snapshot Compatibility Exception:** EF Core `ModelSnapshot` and historical `.Designer.cs` migrations key entity types by CLR full name (e.g., `Berynx.Domain.Invoicing.M10Invoice`). Each entity is separated into its own business-named file (`Invoice.cs`, `InvoiceLine.cs`, etc.) while retaining its existing CLR type name and namespace so `has-pending-model-changes` remains zero and no historical migrations are altered.
- **Automated Architecture Gate:** `backend/tests/Berynx.UnitTests/Architecture/CleanArchitectureTests.cs` verifies layer dependency direction and ensures refactored Minimal API endpoint classes do not inject `BerynxDbContext`.

---

## Module 1: M10 — Sales Invoicing (COMPLETED)

- **Before:** Monolithic `M10Endpoints.cs` (999+ lines) injecting `BerynxDbContext` directly; `M10Entities.cs` with 5 entities; `M10Rules.cs` mixing billing/tax/cancellation/collection rules; inline EF configurations in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/Invoicing/`):** `InvoiceEndpoints.cs`, `EInvoiceEndpoints.cs`, `InvoiceSettingsEndpoints.cs`, `InvoicingModuleEndpoints.cs` (thin route binding + `ApplicationResultHttpMapper`, zero `BerynxDbContext`).
  - **Application (`Berynx.Application/Invoicing/`):** `IInvoiceReadStore.cs`, `IInvoiceWriteStore.cs`, `Commands/*` (`CreateInvoiceDraft`, `CancelInvoiceDraft`, `PostInvoice`, `CancelPostedInvoice`, `RecordEInvoice`, `CancelIrn`, `UpdateInvoicingSettings`), `Queries/*` (`GetEligibleChallans`, `ListInvoices`, `GetInvoiceById`, `GetInvoicingSettings`).
  - **Domain (`Berynx.Domain/Invoicing/`):** `Invoice.cs`, `InvoiceLine.cs`, `InvoiceCharge.cs`, `InvoiceChallan.cs`, `InvoiceEvent.cs`; `Policies/InvoiceBillingPolicy.cs`, `InvoiceTaxPolicy.cs`, `InvoiceCancellationPolicy.cs`, `InvoiceCollectionPolicy.cs`; `M10Rules.cs` facade.
  - **Infrastructure (`Berynx.Infrastructure/`):** `Invoicing/EfInvoiceReadStore.cs`, `Invoicing/EfInvoiceWriteStore.cs`, `Persistence/Configurations/Invoicing/{Invoice,InvoiceLine,InvoiceCharge,InvoiceChallan,InvoiceEvent}Configuration.cs`, `Persistence/TenantSetupJson.cs`, `Persistence/LedgerMappingResolver.cs`.
- **Routes preserved:** All `/api/v1/m10/*` routes unchanged.
- **DI updates:** `AddInvoicingModule()` in `Program.cs` + `ITenantModuleAccess` in `M02AccessService`.
- **Verification:** `dotnet test Berynx.UnitTests.csproj -c Release`: **190 passed, 0 failed** (includes `CleanArchitectureTests` + `InvoiceHandlerTests`); `dotnet ef migrations has-pending-model-changes`: **No changes**.
- **Next exact module:** M11 — Receivables.

---

## Module 2: M11 — Receivables (COMPLETED)

- **Before:** Monolithic `M11Endpoints.cs` injecting `BerynxDbContext` directly; `M11Entities.cs` with 6 entities; `M11Rules.cs` mixing receipt allocation, cheque lifecycle, advance refund, and credit/debit note policies; inline EF configurations in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/Receivables/`):** `ReceiptEndpoints.cs`, `CreditDebitNoteEndpoints.cs`, `CollectionPromiseEndpoints.cs`, `ReceivablesModuleEndpoints.cs` (thin route binding + `ApplicationResultHttpMapper`, zero `BerynxDbContext`).
  - **Application (`Berynx.Application/Receivables/`):** `IReceivablesReadStore.cs`, `IReceivablesWriteStore.cs`, `Commands/*` (`CreateReceiptDraftHandler`, `PostReceiptHandler`, `CancelReceiptHandler`, `ChequeActionHandler`, `RefundAdvanceHandler`, `CreateNoteDraftHandler`, `PostNoteHandler`, `CancelNoteHandler`, `CreatePromiseHandler`), `Queries/*` (`GetReceiptOptionsHandler`, `GetOpenInvoicesHandler`, `GetCustomerStatementHandler`, `ListReceiptsHandler`, `ListNotesHandler`).
  - **Domain (`Berynx.Domain/Receivables/`):** `Receipt.cs`, `ReceiptAllocation.cs`, `PromiseToPay.cs`, `ReceivableEvent.cs`, `CreditDebitNote.cs`, `CreditDebitNoteEvent.cs`; `Policies/ReceiptAllocationPolicy.cs`, `ChequeLifecyclePolicy.cs`, `AdvanceRefundPolicy.cs`, `CreditDebitNotePolicy.cs`; `M11Rules.cs` facade.
  - **Infrastructure (`Berynx.Infrastructure/`):** `Receivables/EfReceivablesReadStore.cs`, `Receivables/EfReceivablesWriteStore.cs`, `Persistence/Configurations/Receivables/{Receipt,ReceiptAllocation,PromiseToPay,ReceivableEvent,Note,NoteEvent}Configuration.cs`.
- **Routes preserved:** All `/api/v1/m11/*` routes unchanged.
- **DI updates:** `AddReceivablesModule()` in `Program.cs`.
- **Verification:** `dotnet build backend/Berynx.Construction360.slnx -c Release --no-restore --disable-build-servers -m:1`: **0 warnings, 0 errors**; `dotnet test Berynx.UnitTests.csproj -c Release --no-build`: **190 passed, 0 failed** (includes `CleanArchitectureTests` covering M10 + M11 endpoints); `dotnet ef migrations has-pending-model-changes`: **No changes**; `git diff --check`: **PASS**.
- **Next exact module:** M12 — Accounting (`M12Endpoints.cs` → `VoucherEndpoints.cs`, `LedgerEndpoints.cs`, `FinancialStatementEndpoints.cs`, `PeriodControlEndpoints.cs`, `ChartOfAccountsEndpoints.cs`, `LedgerMappingEndpoints.cs`; `M12Entities.cs` → individual entity files; `BerynxDbContext` M12 configurations → `Configurations/Accounting/`), followed by M06, M07, M08, M09, M01–M05, M13–M19 in documented sequence.

---

## Module 3: M12 — Accounting (COMPLETED)

- **Before:** Monolithic `M12Endpoints.cs` (570 lines) and `M12LedgerMappingEndpoints.cs` (169 lines) injecting `BerynxDbContext` and `OnboardingStore` directly; `M12Entities.cs` with 6 entities and `M12LedgerMapping.cs` with mapping entities/codes/rules; `M12Rules.cs` mixing voucher/control-account/period-lock policies; `M12LedgerMappingResolver.cs` in API; inline EF configurations in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/Accounting/`):** `ChartOfAccountsEndpoints.cs`, `LedgerMappingEndpoints.cs`, `VoucherEndpoints.cs`, `LedgerEndpoints.cs`, `FinancialStatementEndpoints.cs`, `PeriodControlEndpoints.cs`, `AccountingModuleEndpoints.cs` (thin route binding + `ApplicationResultHttpMapper`, zero `BerynxDbContext`).
  - **Application (`Berynx.Application/Accounting/`):** `IAccountingReadStore.cs`, `IAccountingWriteStore.cs`, `Commands/Accounts/AccountCommandHandlers.cs`, `Commands/Vouchers/VoucherCommandHandlers.cs`, `Commands/Periods/PeriodCommandHandlers.cs`, `Commands/LedgerMappings/LedgerMappingCommandHandlers.cs`, `Queries/AccountingQueryHandlers.cs`.
  - **Domain (`Berynx.Domain/Accounting/`):** `Voucher.cs`, `VoucherLine.cs`, `FinancialPeriod.cs`, `VoucherNumberCounter.cs`, `VoucherEvent.cs`, `PeriodEvent.cs`, `LedgerMapping.cs`, `LedgerMappingEvent.cs`, `MappingCodes.cs`; `Policies/VoucherPolicy.cs`, `Policies/PeriodLockPolicy.cs`, `Policies/LedgerMappingPolicy.cs`; `M12Rules.cs` facade.
  - **Infrastructure (`Berynx.Infrastructure/`):** `Accounting/EfAccountingReadStore.cs`, `Accounting/EfAccountingWriteStore.cs`, `Persistence/LedgerMappingResolver.cs`, `Persistence/Configurations/Accounting/{LedgerMapping,LedgerMappingEvent,Voucher,VoucherLine,FinancialPeriod,VoucherNumberCounter,VoucherEvent,PeriodEvent}Configuration.cs`.
- **Routes preserved:** All `/api/v1/m12/*` routes unchanged.
- **DI updates:** `AddAccountingModule()` in `Program.cs`.
- **Verification:** `dotnet build backend/Berynx.Construction360.slnx -c Release --no-restore --disable-build-servers -m:1`: **0 warnings, 0 errors**; `dotnet test backend/tests/Berynx.UnitTests/Berynx.UnitTests.csproj -c Release --no-build --disable-build-servers`: **190 passed, 0 failed** (includes `CleanArchitectureTests` covering M10 + M11 + M12 endpoints); `dotnet ef migrations has-pending-model-changes --configuration Release --no-build`: **No changes**; `git diff --check`: **PASS**.
- **Next exact module:** M06 — Sales Orders, followed by M07, M08, M09, M01–M05, M13–M19 in documented sequence.

---

## Module 4: M06 — Sales Orders (COMPLETED)

- **Before:** Monolithic `M06Endpoints.cs` (1,610 lines) injecting `BerynxDbContext`, `OnboardingStore`, and `M03MasterService` directly; `M06Entities.cs` with 9 entities; `M06Rules.cs` mixing order transition and schedule tolerance rules; inline EF configurations in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/SalesOrders/`):** `SalesOrderEndpoints.cs`, `DeliveryScheduleEndpoints.cs`, `SalesOrderAmendmentEndpoints.cs`, `SalesOrderSettingsEndpoints.cs`, `SalesOrdersModuleEndpoints.cs` (thin route binding + `ApplicationResultHttpMapper`, zero `BerynxDbContext`), plus `Masters/M03MasterPricingAdapter.cs`.
  - **Application (`Berynx.Application/SalesOrders/`):** `SalesOrderContracts.cs`, `ISalesOrderReadStore.cs`, `ISalesOrderWriteStore.cs`, `Commands/Orders/SalesOrderCommandHandlers.cs`, `Commands/Schedules/DeliveryScheduleCommandHandlers.cs`, `Commands/Amendments/SalesOrderAmendmentCommandHandlers.cs`, `Commands/Settings/SalesOrderSettingsCommandHandlers.cs`, `Queries/SalesOrderQueryHandlers.cs`, plus `Masters/IMasterPricingResolver.cs`, `Common/ApplicationResult.cs` (`Accepted`), and `Tenancy/ITenantModuleAccess.cs` (`CanAccess`).
  - **Domain (`Berynx.Domain/SalesOrders/`):** `SalesOrder.cs`, `SalesOrderLine.cs`, `SalesOrderCharge.cs`, `QuotationAllocation.cs`, `QuotationChargeAllocation.cs`, `DeliverySchedule.cs`, `SalesOrderAmendment.cs`, `SalesOrderActivity.cs`, `SalesOrderLinkedDocument.cs`; `Policies/SalesOrderTransitionPolicy.cs`, `Policies/ScheduleTolerancePolicy.cs`; `M06Rules.cs` facade.
  - **Infrastructure (`Berynx.Infrastructure/`):** `SalesOrders/EfSalesOrderReadStore.cs`, `SalesOrders/EfSalesOrderWriteStore.cs`, `Persistence/Configurations/SalesOrders/{SalesOrder,SalesOrderLine,SalesOrderCharge,QuotationAllocation,QuotationChargeAllocation,DeliverySchedule,SalesOrderAmendment,SalesOrderActivity,SalesOrderLinkedDocument}Configuration.cs`.
- **Routes preserved:** All `/api/v1/m06/*` routes unchanged.
- **DI updates:** `AddSalesOrdersModule()` in `Program.cs`.
- **Verification:** `dotnet build backend/Berynx.Construction360.slnx -c Release --no-restore --disable-build-servers -m:1`: **0 warnings, 0 errors**; `dotnet test backend/tests/Berynx.UnitTests/Berynx.UnitTests.csproj -c Release --no-build --disable-build-servers`: **190 passed, 0 failed** (includes `CleanArchitectureTests` covering M10 + M11 + M12 + M06 endpoints); `dotnet ef migrations has-pending-model-changes --configuration Release --no-build`: **No changes**; `git diff --check`: **PASS**.
- **Next exact module:** M07 — Procurement, followed by M08, M09, M01–M05, M13–M19 in documented sequence.

---

## Module 5: M07 — Procurement (COMPLETED)

- **Before:** Monolithic `M07Endpoints.cs` (897 lines) injecting `BerynxDbContext` and `OnboardingStore` directly; `M07Entities.cs` with 11 entities; `M07Rules.cs` mixing PO transitions, goods receipt tolerances, and supplier settlement rules; inline EF configurations in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/Procurement/`):** `PurchaseOrderEndpoints.cs`, `GoodsReceiptEndpoints.cs`, `ProcurementSettingsEndpoints.cs`, `ProcurementModuleEndpoints.cs` (thin route binding + `ApplicationResultHttpMapper`, zero `BerynxDbContext`).
  - **Application (`Berynx.Application/Procurement/`):** `M07Contracts.cs`, `IProcurementReadStore.cs`, `IProcurementWriteStore.cs`, `Commands/PurchaseOrders/PurchaseOrderCommandHandlers.cs`, `Commands/GoodsReceipts/GoodsReceiptCommandHandlers.cs`, `Commands/Settings/ProcurementSettingsCommandHandlers.cs`, `Queries/ProcurementQueryHandlers.cs`.
  - **Domain (`Berynx.Domain/Procurement/`):** `PurchaseOrder.cs`, `PurchaseOrderLine.cs`, `PurchaseOrderCharge.cs`, `GoodsReceipt.cs`, `GoodsReceiptLine.cs`, `SupplierInvoice.cs`, `SupplierInvoiceLine.cs`, `SupplierPayment.cs`, `SupplierPaymentAllocation.cs`, `ProcurementActivity.cs`, `ProcurementNumberCounter.cs`; `Policies/PurchaseOrderTransitionPolicy.cs`, `Policies/GoodsReceiptTolerancePolicy.cs`, `Policies/SupplierSettlementPolicy.cs`; `M07Rules.cs` facade.
  - **Infrastructure (`Berynx.Infrastructure/`):** `Procurement/EfProcurementReadStore.cs`, `Procurement/EfProcurementWriteStore.cs`, `Persistence/Configurations/Procurement/{PurchaseOrder,PurchaseOrderLine,PurchaseOrderCharge,GoodsReceipt,GoodsReceiptLine,SupplierInvoice,SupplierInvoiceLine,SupplierPayment,SupplierPaymentAllocation,ProcurementActivity,ProcurementNumberCounter}Configuration.cs`.
- **Routes preserved:** All `/api/v1/m07/*` routes unchanged.
- **DI updates:** `AddProcurementModule()` in `Program.cs`.
- **Verification:** `dotnet build backend/Berynx.Construction360.slnx -c Release --no-restore --disable-build-servers -m:1`: **0 warnings, 0 errors**; `dotnet test backend/tests/Berynx.UnitTests/Berynx.UnitTests.csproj -c Release --no-build --disable-build-servers`: **190 passed, 0 failed** (includes `CleanArchitectureTests` covering M10 + M11 + M12 + M06 + M07 endpoints); `dotnet ef migrations has-pending-model-changes --configuration Release --no-build`: **No changes**; `git diff --check`: **PASS**.
- **Next exact module:** M08 — Delivery / RMC Pour & Dispatch, followed by M09, M01–M05, M13–M19 in documented sequence.

---

## Module 6: M08 — Delivery / RMC Pour & Dispatch (COMPLETED)

- **Before:** Monolithic `M08Endpoints.cs` (945 lines) injecting `BerynxDbContext` directly and calling static `M09Endpoints`; `M08Entities.cs` with 5 entities; `M08Rules.cs` mixing trip/pour transitions, trip planning, trip charges, and receiver evidence policies; inline EF configurations in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/Delivery/`):** `DispatchBoardEndpoints.cs`, `DeliveryPourEndpoints.cs`, `DeliveryTripEndpoints.cs`, `DeliveryEvidenceEndpoints.cs`, `DeliveryModuleEndpoints.cs` (thin route binding + `ApplicationResultHttpMapper`, zero `BerynxDbContext`), plus `DeliveryChallans/M09ChallanSyncAdapter.cs`.
  - **Application (`Berynx.Application/Delivery/`):** `DeliveryContracts.cs`, `IDeliveryReadStore.cs`, `IDeliveryWriteStore.cs`, `Commands/Pours/PourCommandHandlers.cs`, `Commands/Trips/TripCommandHandlers.cs`, `Commands/Evidence/EvidenceCommandHandlers.cs`, `Queries/DeliveryQueryHandlers.cs`, plus `DeliveryChallans/IChallanSyncService.cs`, `Common/ApplicationResult.cs` (`ServiceUnavailable`), and `Tenancy/ITenantModuleAccess.cs` (`RequireModule`).
  - **Domain (`Berynx.Domain/Delivery/`):** `Pour.cs`, `Trip.cs`, `TripEvent.cs`, `DriverAction.cs`, `ReceiverChallenge.cs`; `Policies/DeliveryTransitionPolicy.cs`, `Policies/TripPlanningPolicy.cs`, `Policies/TripChargePolicy.cs`, `Policies/ReceiverEvidencePolicy.cs`; `M08Rules.cs` facade.
  - **Infrastructure (`Berynx.Infrastructure/`):** `Delivery/EfDeliveryReadStore.cs`, `Delivery/EfDeliveryWriteStore.cs`, `Persistence/Configurations/Delivery/{Pour,Trip,TripEvent,DriverAction,ReceiverChallenge}Configuration.cs`.
- **Routes preserved:** All `/api/v1/m08/*` routes unchanged.
- **DI updates:** `AddDeliveryModule()` in `Program.cs`.
- **Verification:** `dotnet build backend/Berynx.Construction360.slnx -c Release --no-restore --disable-build-servers -m:1`: **0 warnings, 0 errors**; `dotnet test backend/tests/Berynx.UnitTests/Berynx.UnitTests.csproj -c Release --no-build --disable-build-servers`: **190 passed, 0 failed** (includes `CleanArchitectureTests` covering M10 + M11 + M12 + M06 + M07 + M08 endpoints); `dotnet ef migrations has-pending-model-changes --configuration Release --no-build`: **No changes**; `git diff --check`: **PASS**.
- **Next exact module:** M09 — Delivery Challans, followed by M01–M05, M13–M19 in documented sequence.

---

## Module 7: M09 — Delivery Challans (COMPLETED)

- **Before:** Monolithic `M09Endpoints.cs` (275 lines) injecting `BerynxDbContext` and `OnboardingStore` directly and exposing static `CreateFromCompletedTrip` / `SyncReceiverVerification` helpers; `M09Entities.cs` with 4 entities; `M09Rules.cs`; inline EF configurations in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/DeliveryChallans/`):** `DeliveryChallanEndpoints.cs`, `DeliveryChallansModuleEndpoints.cs` (thin route binding + `ApplicationResultHttpMapper`, zero `BerynxDbContext`).
  - **Application (`Berynx.Application/DeliveryChallans/`):** `M09Contracts.cs`, `IChallanReadStore.cs`, `IChallanSyncService.cs`, `Queries/ChallanQueryHandlers.cs`.
  - **Domain (`Berynx.Domain/DeliveryChallans/`):** `DeliveryChallan.cs`, `ChallanRevision.cs`, `ChallanEvent.cs`, `ChallanNumberCounter.cs`; `Policies/ChallanPolicy.cs`; `M09Rules.cs` facade.
  - **Infrastructure (`Berynx.Infrastructure/`):** `DeliveryChallans/EfChallanReadStore.cs`, `DeliveryChallans/EfChallanSyncService.cs`, `Persistence/Configurations/DeliveryChallans/{DeliveryChallan,ChallanRevision,ChallanEvent,ChallanNumberCounter}Configuration.cs`.
- **Routes preserved:** All `/api/v1/m09/*` routes unchanged.
- **DI updates:** `AddDeliveryChallansModule()` in `Program.cs` (and removed temporary `M09ChallanSyncAdapter` from `DeliveryModuleEndpoints.cs`).
- **Verification:** `dotnet build backend/Berynx.Construction360.slnx -c Release --no-restore --disable-build-servers -m:1`: **0 warnings, 0 errors**; `dotnet test backend/tests/Berynx.UnitTests/Berynx.UnitTests.csproj -c Release --no-build --disable-build-servers`: **190 passed, 0 failed** (includes `CleanArchitectureTests` covering M10 + M11 + M12 + M06 + M07 + M08 + M09 endpoints); `dotnet ef migrations has-pending-model-changes --configuration Release --no-build`: **No changes**; `git diff --check`: **PASS**.
- **Next exact module:** M01 — Onboarding & Setup, followed by M02–M05 and M13–M19 in documented sequence.

---

## Module 8: M01 — Onboarding & Platform SaaS (COMPLETED)

- **Before:** Monolithic `OnboardingEndpoints.cs` (410 lines) and `PlatformSaaSEndpoints.cs` (591 lines) injecting `BerynxDbContext` and `DbContextOptions<BerynxDbContext>` directly; inline EF configurations in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/Onboarding/`):** `AuthSessionEndpoints.cs`, `PlatformTenantEndpoints.cs`, `PlatformPlanEndpoints.cs`, `PlatformSubscriptionEndpoints.cs`, `TenantSetupEndpoints.cs`, `OpeningBalanceEndpoints.cs`, `OnboardingModuleEndpoints.cs` (thin route binding + `ApplicationResultHttpMapper`, zero `BerynxDbContext`).
  - **Application (`Berynx.Application/Onboarding/`):** `OnboardingContracts.cs`, `IOnboardingReadStore.cs`, `IOnboardingWriteStore.cs`, `Commands/OnboardingCommandHandlers.cs`, `Queries/OnboardingQueryHandlers.cs`, plus `Common/ApplicationResult.cs` (`ValidationProblem`, `Gone`).
  - **Infrastructure (`Berynx.Infrastructure/`):** `Onboarding/EfOnboardingReadStore.cs`, `Onboarding/EfOnboardingWriteStore.cs`, `Persistence/Configurations/Onboarding/{Tenant,PlatformPlan,PlatformModule,PlatformPlanModule,TenantSubscription,TenantModuleEntitlement,SaaSLicenseAuditEvent,TenantApiUsage,OpeningItem,SetupEvent}Configuration.cs`.
- **Routes preserved:** All `/api/v1/auth/*`, `/api/v1/platform/*`, `/api/v1/onboarding/*`, and `/api/v1/openings/*` routes unchanged.
- **DI updates:** `AddOnboardingModule()` in `Program.cs`.
- **Verification:** `dotnet build backend/Berynx.Construction360.slnx -c Release --no-restore --disable-build-servers -m:1`: **0 warnings, 0 errors**; `dotnet test backend/tests/Berynx.UnitTests/Berynx.UnitTests.csproj -c Release --no-build --disable-build-servers`: **190 passed, 0 failed** (includes `CleanArchitectureTests` covering M10 + M11 + M12 + M06 + M07 + M08 + M09 + M01 endpoints); `dotnet ef migrations has-pending-model-changes --configuration Release --no-build`: **No changes**; `git diff --check`: **PASS**.
- **Next exact module:** M02 — Identity & Access, followed by M03–M05 and M13–M19 in documented sequence.

---

## Module 9: M02 — Identity & Access (COMPLETED)

- **Before:** Monolithic `M02Endpoints.cs` (1,393 lines) injecting `BerynxDbContext` directly across user, role, approval workflow, delegation, audit, and profile/session endpoints; `M02Entities.cs` with 19 entities; `M02Rules.cs`; inline EF configurations in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/IdentityAccess/`):** `AuthEndpoints.cs`, `UserAccessEndpoints.cs`, `RolePermissionEndpoints.cs`, `ApprovalWorkflowEndpoints.cs`, `DelegationAuditEndpoints.cs`, `ProfileSessionEndpoints.cs`, `IdentityAccessModuleEndpoints.cs` (thin route binding + `ApplicationResultHttpMapper`, zero `BerynxDbContext`).
  - **Application (`Berynx.Application/IdentityAccess/` & `Tenancy/`):** `IdentityAccessContracts.cs`, `IIdentityAccessReadStore.cs`, `IIdentityAccessWriteStore.cs`, `Tenancy/ITenantEntitlementService.cs`, `Commands/{SecurityPolicyCommands,UserAccessCommands,RoleCommands,ApprovalWorkflowCommands,DelegationCommands,ProfileMfaCommands}.cs`, `Queries/{SecurityPolicyQueries,UserAccessQueries,RoleQueries,ApprovalWorkflowQueries,DelegationAuditQueries,ProfileSessionQueries}.cs`.
  - **Domain (`Berynx.Domain/IdentityAccess/`):** 19 entity files (`User.cs`, `Role.cs`, `RolePermission.cs`, `UserRole.cs`, `ApprovalRule.cs`, `ApprovalLevel.cs`, `ApprovalRequest.cs`, `ApprovalDecision.cs`, `ApprovalTaskAssignment.cs`, `Delegation.cs`, `AuditEvent.cs`, `Notification.cs`, `ProviderSession.cs`, `PermissionCatalog.cs`, `SystemRoleTemplate.cs`, `SystemRolePermission.cs`, `AuthSession.cs`, `RefreshToken.cs`, `AuthChallenge.cs`); `Policies/{PermissionScopePolicy,ApprovalRulePolicy,DelegationPolicy}.cs`; `M02Rules.cs` facade.
  - **Infrastructure (`Berynx.Infrastructure/`):** `IdentityAccess/{IdentityAccessAuditHelper,EfIdentityAccessReadStore,EfIdentityAccessWriteStore}.cs`, `Persistence/Configurations/IdentityAccess/*Configuration.cs` (20 configuration files).
- **Routes preserved:** All `/api/v1/m02/auth/*` and `/api/v1/m02/*` routes unchanged.
- **DI updates:** `AddIdentityAccessModule()` in `Program.cs`.
- **Verification:** `dotnet build backend/Berynx.Construction360.slnx -c Release --no-restore --disable-build-servers -m:1`: **0 warnings, 0 errors**; `dotnet test backend/tests/Berynx.UnitTests/Berynx.UnitTests.csproj -c Release --no-build --disable-build-servers`: **190 passed, 0 failed** (includes `CleanArchitectureTests` covering M10 + M11 + M12 + M06 + M07 + M08 + M09 + M01 + M02 endpoints); `dotnet ef migrations has-pending-model-changes --configuration Release --no-build`: **No changes**; `git diff --check`: **PASS**.
- **Next exact module:** M03 — Masters, followed by M04–M05 and M13–M19 in documented sequence.

---

## Module 10: M03 — Masters (COMPLETED)

- **Before:** Monolithic `M03Endpoints.cs` (3,150 lines) injecting `BerynxDbContext` directly across party, customer 360, credit override, bank accounts, sites, contacts, plants, products, taxes, price lists, RMC rate cards, fleet, units/terms/charges, and bulk import endpoints; `M03Entities.cs` with 22 entities; inline EF configurations in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/Masters/`):** `PartyEndpoints.cs`, `SiteContactEndpoints.cs`, `CatalogTaxEndpoints.cs`, `PricingEndpoints.cs`, `FleetEndpoints.cs`, `CommercialImportEndpoints.cs`, `MastersModuleEndpoints.cs` (thin route binding + `ApplicationResultHttpMapper`, zero `BerynxDbContext`).
  - **Application (`Berynx.Application/Masters/`):** `MastersContracts.cs`, `IMasterService.cs`, `IMastersReadStore.cs`, `IMastersWriteStore.cs`, `Queries/{PartyCustomerQueries,SiteContactQueries,CatalogTaxPricingQueries,FleetCommercialQueries}.cs`, `Commands/{PartyCustomerCommands,SiteContactCommands,CatalogTaxPricingCommands,FleetCommercialImportCommands}.cs`.
  - **Domain (`Berynx.Domain/Masters/`):** 22 entity files (`Party.cs`, `PartyRole.cs`, `PartyBankAccount.cs`, `PartyMerge.cs`, `Site.cs`, `Contact.cs`, `Plant.cs`, `Product.cs`, `TaxRate.cs`, `CategoryTaxOverride.cs`, `Unit.cs`, `UnitConversion.cs`, `PriceList.cs`, `PriceListLine.cs`, `RmcRateCard.cs`, `Vehicle.cs`, `Driver.cs`, `Equipment.cs`, `PaymentTerm.cs`, `ChargeType.cs`, `ImportBatch.cs`, `ImportRowError.cs`); `Policies/MasterNormalizationPolicy.cs`.
  - **Infrastructure (`Berynx.Infrastructure/`):** `Masters/EfMastersReadStore.cs`, `Masters/EfMastersWriteStore.{PartiesSitesContacts,CatalogTaxPricing,FleetCommercialImports}.cs`, `Persistence/Configurations/Masters/*Configuration.cs` (22 configuration files).
- **Routes preserved:** All `/api/v1/m03/*` routes unchanged.
- **DI updates:** `AddMastersModule()` in `Program.cs`.
- **Verification:** `dotnet build backend/Berynx.Construction360.slnx -c Release --no-restore --disable-build-servers -m:1`: **0 warnings, 0 errors**; `dotnet test backend/tests/Berynx.UnitTests/Berynx.UnitTests.csproj -c Release --no-build --disable-build-servers`: **190 passed, 0 failed** (includes `CleanArchitectureTests` covering M10 + M11 + M12 + M06 + M07 + M08 + M09 + M01 + M02 + M03 endpoints); `dotnet ef migrations has-pending-model-changes --configuration Release --no-build`: **No changes**; `git diff --check`: **PASS**.
- **Next exact module:** M04 — CRM / Enquiries, followed by M05 and M13–M19 in documented sequence.

---

## Module 11: M04 — CRM / Enquiries (COMPLETED)

- **Before:** Monolithic `M04Endpoints.cs` (1,055 lines) injecting `BerynxDbContext` directly across enquiry, follow-up, analytics, assignment rule, inactive reassignment, and SLA notification endpoints; `M04Entities.cs` with 9 entities; inline EF configurations in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/Crm/`):** `EnquiryEndpoints.cs`, `AssignmentSlaEndpoints.cs`, `CrmModuleEndpoints.cs` (thin route binding + `ApplicationResultHttpMapper`, zero `BerynxDbContext`).
  - **Application (`Berynx.Application/Crm/`):** `CrmContracts.cs`, `ICrmReadStore.cs`, `ICrmWriteStore.cs`, `Queries/CrmQueryHandlers.cs`, `Commands/CrmCommandHandlers.cs`.
  - **Domain (`Berynx.Domain/Crm/`):** 9 entity files (`Enquiry.cs`, `EnquiryLine.cs`, `EnquiryActivity.cs`, `FollowUp.cs`, `AssignmentAudit.cs`, `NumberCounter.cs`, `AssignmentCursor.cs`, `AssignmentRule.cs`, `SlaAlert.cs`); `Policies/EnquiryWorkflowPolicy.cs`.
  - **Infrastructure (`Berynx.Infrastructure/`):** `Crm/EfCrmReadStore.cs`, `Crm/EfCrmWriteStore.cs`, `Persistence/Configurations/Crm/*Configuration.cs` (9 configuration files).
- **Routes preserved:** All `/api/v1/m04/*` routes unchanged.
- **DI updates:** `AddCrmModule()` in `Program.cs`.
- **Verification:** `dotnet build backend/Berynx.Construction360.slnx -c Release --no-restore --disable-build-servers -m:1`: **0 warnings, 0 errors**; `dotnet test backend/tests/Berynx.UnitTests/Berynx.UnitTests.csproj -c Release --no-build --disable-build-servers`: **190 passed, 0 failed** (includes `CleanArchitectureTests` covering M10 + M11 + M12 + M06 + M07 + M08 + M09 + M01 + M02 + M03 + M04 endpoints); `dotnet ef migrations has-pending-model-changes --configuration Release --no-build`: **No changes**; `git diff --check`: **PASS**.
- **Next exact module:** M05 — Quotations, followed by M13–M19 in documented sequence.

---

## Module 12: M05 — Quotations (COMPLETED)

- **Before:** Monolithic `M05Endpoints.cs` (1,102 lines) injecting `BerynxDbContext` and `DbContextOptions<BerynxDbContext>` directly across quotation CRUD, revision, clone, issue, cancel, print, customer history, and public OTP/decision endpoints; `M05Entities.cs` with 5 entities; inline EF configurations in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/Quotations/`):** `QuotationEndpoints.cs`, `PublicQuotationEndpoints.cs`, `QuotationsModuleEndpoints.cs` (thin route binding + `ApplicationResultHttpMapper`, zero `BerynxDbContext`).
  - **Application (`Berynx.Application/Quotations/` & `Tenancy/`):** `IM05CustomerOtpProvider.cs`, `QuotationsContracts.cs`, `IQuotationsReadStore.cs`, `IQuotationsWriteStore.cs`, `Queries/QuotationQueryHandlers.cs`, `Commands/QuotationCommandHandlers.cs`, plus `ITenantEntitlementService.RequirePublicModule(...)`.
  - **Domain (`Berynx.Domain/Quotations/`):** 5 entity files (`Quotation.cs`, `QuotationLine.cs`, `QuotationCharge.cs`, `QuotationLink.cs`, `QuotationActivity.cs`); `Policies/QuotationPolicy.cs`.
  - **Infrastructure (`Berynx.Infrastructure/`):** `Quotations/UnconfiguredM05CustomerOtpProvider.cs`, `Quotations/EfQuotationsReadStore.cs`, `Quotations/EfQuotationsWriteStore.cs`, `Persistence/Configurations/Quotations/*Configuration.cs` (5 configuration files).
- **Routes preserved:** All `/api/v1/m05/*` and `/api/v1/m05/public/quotes/*` routes unchanged.
- **DI updates:** `AddQuotationsModule()` in `Program.cs`.
- **Verification:** `dotnet build backend/Berynx.Construction360.slnx -c Release --no-restore --disable-build-servers -m:1`: **0 warnings, 0 errors**; `dotnet test backend/tests/Berynx.UnitTests/Berynx.UnitTests.csproj -c Release --no-build --disable-build-servers`: **190 passed, 0 failed** (includes `CleanArchitectureTests` covering M10 + M11 + M12 + M06 + M07 + M08 + M09 + M01 + M02 + M03 + M04 + M05 endpoints); `dotnet ef migrations has-pending-model-changes --configuration Release --no-build`: **No changes**; `git diff --check`: **PASS**.
- **Next exact module:** M13–M19 in documented sequence.

---

## Module 13: M13 — GST (COMPLETED)

- **Before:** Monolithic `M13Endpoints.cs` (250 lines) injecting `BerynxDbContext` directly across GST workspace, GSTR-1 export, exception review, and filing endpoints; `M13Entities.cs` with 2 entities; `M13Rules.cs`; inline EF configurations in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/Gst/`):** `GstReturnEndpoints.cs`, `GstModuleEndpoints.cs` (thin route binding + `ApplicationResultHttpMapper`, zero `BerynxDbContext`).
  - **Application (`Berynx.Application/Gst/`):** `IGstReadStore.cs`, `IGstWriteStore.cs`, `Queries/GstQueryHandlers.cs`, `Commands/GstCommandHandlers.cs`.
  - **Domain (`Berynx.Domain/Gst/`):** 2 entity files (`GstPeriod.cs`, `ExceptionReview.cs`); `Policies/GstFilingPolicy.cs`; `M13Rules.cs` facade.
  - **Infrastructure (`Berynx.Infrastructure/`):** `Gst/EfGstReadStore.cs`, `Gst/EfGstWriteStore.cs`, `Persistence/Configurations/Gst/{GstPeriod,ExceptionReview}Configuration.cs`.
- **Routes preserved:** All `/api/v1/m13/*` routes unchanged.
- **DI updates:** `AddGstModule()` in `Program.cs`.
- **Verification:** `dotnet build backend/Berynx.Construction360.slnx -c Release --no-restore --disable-build-servers -m:1`: **0 warnings, 0 errors**; `dotnet test backend/tests/Berynx.UnitTests/Berynx.UnitTests.csproj -c Release --no-build --disable-build-servers`: **190 passed, 0 failed** (includes `CleanArchitectureTests` covering M10–M13, M06–M09, M01–M05 endpoints); `dotnet ef migrations has-pending-model-changes --configuration Release --no-build`: **No changes**; `git diff --check`: **PASS**.
- **Next exact module:** M14 — Expenses, followed by M16–M19 in documented sequence.


---

## Module 14: M14 — Expenses (COMPLETED)

- **Before:** Monolithic `M14Endpoints.cs` (264 lines) injecting `BerynxDbContext` and `OnboardingStore` directly; `M14Entities.cs` with 3 entities; `M14Rules.cs`; inline EF configurations in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/Expenses/`):** `ExpenseEndpoints.cs`, `ExpensesModuleEndpoints.cs` (thin route binding + `ApplicationResultHttpMapper`, zero `BerynxDbContext`).
  - **Application (`Berynx.Application/Expenses/`):** `M14Contracts.cs`, `IExpensesReadStore.cs`, `IExpensesWriteStore.cs`, `Queries/ExpenseQueryHandlers.cs`, `Commands/ExpenseCommandHandlers.cs`.
  - **Domain (`Berynx.Domain/Expenses/`):** 3 entity files (`ExpenseCategory.cs`, `Expense.cs`, `ExpenseEvent.cs`); `Policies/ExpensePolicy.cs`; `M14Rules.cs` facade.
  - **Infrastructure (`Berynx.Infrastructure/`):** `Expenses/EfExpensesReadStore.cs`, `Expenses/EfExpensesWriteStore.cs`, `Persistence/Configurations/Expenses/{ExpenseCategory,Expense,ExpenseEvent}Configuration.cs`.
- **Routes preserved:** All `/api/v1/m14/*` routes unchanged.
- **DI updates:** `AddExpensesModule()` in `Program.cs`.

---

## Module 15: M15 — Dashboard (COMPLETED)

- **Before:** Monolithic `M15Endpoints.cs` (154 lines) injecting `BerynxDbContext` directly across sales, invoicing, delivery, challans, expenses, approvals, and receivables queries.
- **After:**
  - **API (`Berynx.Api/Dashboard/`):** `DashboardEndpoints.cs`, `DashboardModuleEndpoints.cs` (thin route binding, zero `BerynxDbContext`).
  - **Application (`Berynx.Application/Dashboard/`):** `IDashboardReadStore.cs`, `Queries/DashboardQueryHandlers.cs`.
  - **Infrastructure (`Berynx.Infrastructure/Dashboard/`):** `EfDashboardReadStore.cs`.
- **Routes preserved:** All `/api/v1/m15/*` routes unchanged.
- **DI updates:** `AddDashboardModule()` in `Program.cs`.

---

## Module 16: M16 — Reports (COMPLETED)

- **Before:** Monolithic `M16Endpoints.cs` (244 lines) injecting `BerynxDbContext` directly across report catalog, report generation (`R-S03`, `R-D01`, `R-D04`, `R-X01`), and CSV export logging; `M16Entities.cs`; inline EF configuration in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/Reports/`):** `ReportsEndpoints.cs`, `ReportsModuleEndpoints.cs` (thin route binding, zero `BerynxDbContext`).
  - **Application (`Berynx.Application/Reports/`):** `M16Contracts.cs`, `IReportsReadStore.cs`, `IReportsWriteStore.cs`, `Queries/ReportQueryHandlers.cs`.
  - **Domain (`Berynx.Domain/Reports/`):** `ExportLog.cs`.
  - **Infrastructure (`Berynx.Infrastructure/`):** `Reports/EfReportsReadStore.cs`, `Reports/EfReportsWriteStore.cs`, `Persistence/Configurations/Reports/ExportLogConfiguration.cs`.
- **Routes preserved:** All `/api/v1/m16/*` routes unchanged.
- **DI updates:** `AddReportsModule()` in `Program.cs`.

---

## Module 17: M17 — Promotion (COMPLETED)

- **Before:** Monolithic `M17Endpoints.cs` (198 lines) injecting `BerynxDbContext` directly across catalogue, consents, and anonymous public catalogue endpoints; `M17Entities.cs` with 3 entities; `M17Rules.cs`; inline EF configurations in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/Promotion/`):** `PromotionCatalogueEndpoints.cs`, `PromotionConsentEndpoints.cs`, `PromotionModuleEndpoints.cs` (thin route binding + `ApplicationResultHttpMapper`, zero `BerynxDbContext`).
  - **Application (`Berynx.Application/Promotion/`):** `M17Contracts.cs`, `IPromotionReadStore.cs`, `IPromotionWriteStore.cs`, `Queries/PromotionQueryHandlers.cs`, `Commands/PromotionCommandHandlers.cs`.
  - **Domain (`Berynx.Domain/Promotion/`):** 3 entity files (`CatalogueItem.cs`, `ConsentRecord.cs`, `PromotionEvent.cs`); `Policies/PromotionPolicy.cs`; `M17Rules.cs` facade.
  - **Infrastructure (`Berynx.Infrastructure/`):** `Promotion/EfPromotionReadStore.cs`, `Promotion/EfPromotionWriteStore.cs`, `Persistence/Configurations/Promotion/{CatalogueItem,ConsentRecord,PromotionEvent}Configuration.cs`.
- **Routes preserved:** All `/api/v1/m17/*` and `/public/m17/{tenantId}/catalogue` routes unchanged.
- **DI updates:** `AddPromotionModule()` in `Program.cs`.

---

## Module 18: M18 — Documents (COMPLETED)

- **Before:** `M18Entities.cs` with 2 entities and inline `M18Document` / `M18DocumentEvent` configurations in `BerynxDbContext.cs` (Application/Infrastructure services `IM18DocumentService`, `M18DocumentService`, `FileSystemM18DocumentStorage` were already separated).
- **After:**
  - **Domain (`Berynx.Domain/Documents/`):** `Document.cs`, `DocumentEvent.cs`, `M18DocumentRules.cs`.
  - **Infrastructure (`Berynx.Infrastructure/Persistence/Configurations/Documents/`):** `DocumentConfiguration.cs`, `DocumentEventConfiguration.cs`.

---

## Module 19: M19 — Quality & Disputes (COMPLETED)

- **Before:** Monolithic `M19Endpoints.cs` (539 lines) injecting `BerynxDbContext` directly across samples, test results, acceptance criteria, disputes, dispute evidence, reminders, and quality reports; `M19Entities.cs` with 7 entities; `M19Rules.cs`; inline EF configurations in `BerynxDbContext.cs`.
- **After:**
  - **API (`Berynx.Api/Quality/`):** `QualitySampleEndpoints.cs`, `DisputeEndpoints.cs`, `QualityModuleEndpoints.cs` (thin route binding + `ApplicationResultHttpMapper`, zero `BerynxDbContext`).
  - **Application (`Berynx.Application/Quality/`):** `M19Contracts.cs`, `IQualityReadStore.cs`, `IQualityWriteStore.cs`, `Queries/QualityQueryHandlers.cs`, `Commands/QualityCommandHandlers.cs`.
  - **Domain (`Berynx.Domain/Quality/`):** 7 entity files (`QualityCriteria.cs`, `QualitySample.cs`, `QualityTest.cs`, `Dispute.cs`, `DisputeInvoice.cs`, `DisputeEvidence.cs`, `QualityEvent.cs`); `Policies/QualityPolicy.cs`; `M19Rules.cs` facade.
  - **Infrastructure (`Berynx.Infrastructure/`):** `Quality/EfQualityReadStore.cs`, `Quality/EfQualityWriteStore.cs`, `Persistence/Configurations/Quality/{QualityCriteria,QualitySample,QualityTest,Dispute,DisputeInvoice,DisputeEvidence,QualityEvent}Configuration.cs`.
- **Routes preserved:** All `/api/v1/m19/*` routes unchanged.
- **DI updates:** `AddQualityModule()` in `Program.cs`.

---

## Final Phase 1 Verification (M01–M19 Complete)

- `dotnet build backend/Berynx.Construction360.slnx --configuration Release --no-restore --disable-build-servers -m:1`: **0 warnings, 0 errors**
- `dotnet test backend/tests/Berynx.UnitTests/Berynx.UnitTests.csproj --configuration Release --no-build --disable-build-servers`: **190 passed, 0 failed** (includes `CleanArchitectureTests` covering all M01–M19 endpoint classes)
- `dotnet ef migrations has-pending-model-changes --project src/Berynx.Infrastructure --startup-project src/Berynx.Api --configuration Release --no-build`: **No changes**
- `git diff --check`: **PASS**
- **PostgreSQL integration tests:** **PENDING** (disposable `_test` database not configured in this environment).
