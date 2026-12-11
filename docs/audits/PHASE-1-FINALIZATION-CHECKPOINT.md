# Phase 1 finalization checkpoint

## Supplier offers migration review

The current read-only check confirmed development migration head `20261211152319_P1M07SupplierOffers`, with one history row, 26 columns, one primary key, four tenant-aware foreign keys, two checks and seven indexes. All constraints were validated. The new table was empty. The deployment SQL creates only the new table and indexes and inserts its migration history row. It includes no destructive statements or type changes on existing tables. The separate rollback did not run.

A private pre-attempt PostgreSQL archive passed catalog and full read verification. A restore to a database was not attempted. The deployment command returned psql exit code 3. A separate read-only check then confirmed the expected migration and schema were present, so the executor could not be attributed. No reapplication was attempted. Persistent signed-in supplier offer, comparison and PO evidence remains pending.

The earlier preflight observed predecessor `20261210114615_P1DirectSupplierReceipt` and an absent offer table. Automatic review rejected the initial deployment request under the recoverable-backup rule. The owner later authorized the additive package subject to ADR-009 approval and backup controls. EF reported no model drift after migration generation. [Package and manual order](../../database/scripts/P1-M07/README.md#supplier-offers)

The Angular sign-in page and health proxy returned HTTP 200. The running API returned HTTP 401 for an anonymous supplier-offer request. Browser discovery could not access a local browser in this chat, so these checks did not produce authenticated or persisted UAT evidence.

The read-only M07 verification script now fails if the history entry, offer table, required validated constraints or valid indexes are missing. It passed against the development database.

The Debug regression passed 292 .NET unit tests and 56 API tests. Three additional focused API tests confirmed anonymous denial of supplier-offer reads, creates and edits. The 35 isolated PostgreSQL tests were skipped. Angular passed 140 tests and production compilation, with four existing stylesheet budget warnings. `git diff --check` passed.

## Small-business foundation verification · 11 December 2026

The ten-template milestone passed 291 Release unit tests, 56 API tests, 139 Angular tests and the Angular production build. The 35 isolated PostgreSQL cases, including the new contact and supplier plant fixture, were skipped because the disposable test setting was absent. EF reported no model changes, and `git diff --check` passed. The restarted API returned HTTP 200 for health and HTTP 401 for anonymous requests for the Contacts and Supplier Plants templates. Signed-in workbook persistence and the Local Client UAT journeys remain pending.

For the eight-template milestone, the application was rebuilt and restarted locally. Angular sign-in, proxy health and API health returned HTTP 200. The new initial workbook endpoint returned HTTP 401 to an anonymous request. The Edge window was at sign-in, so Local Client UAT licence changes and persisted transaction evidence still require an authenticated Platform Admin session.

The clean Release API build passed with zero warnings and zero errors. The solution passed 287 unit tests and 56 API tests. The 34 PostgreSQL cases, including the consolidated workbook and Charge Types fixtures, were skipped without a disposable target. Angular passed 139 tests and the production build with four existing stylesheet budget warnings. EF reported no changes since the last migration. `git diff --check` passed.

The local Angular sign-in page, proxied API health and direct API health each returned HTTP 200. Anonymous requests for an M03 Excel template, the product edit workbook and master import history returned HTTP 401. Browser control timed out before authenticated acceptance could start. There are no new persisted UAT record references from this pass.

The read-only PostgreSQL session confirmed database `berynx_construction_dev`, `transaction_read_only=on` and migration head `20261210114615_P1DirectSupplierReceipt`. The disposable PostgreSQL test setting was absent. The product edit workbook persistence fixture, live workbook imports, Company Admin coverage across M00–M19, branch numbering concurrency and approval scenarios remain pending. Current implementation and remaining acceptance are tracked in the [Phase 1 checkpoint](../progress/PHASE-1-CHECKPOINT.md#small-business-foundation-implementation--11-december-2026). Phase 1 is not ready for release sign-off.

The latest Phase 1 checkpoint records the dated Tally voucher download, filed GST period protection, and dated outward invoice, credit note, debit note and reversal reconciliation in the workspace and internal export. The accounting voucher links and signed tax components support the remaining output-ledger tie-out. Earlier dated sections below retain their original verification scope. [Current Phase Mode entry gate](../progress/PHASE-1-CHECKPOINT.md#phase-25-assignment-entry-gate--11-december-2026)

## Database synchronization and current closure

The owner configured the connection through local .NET User Secrets and explicitly approved the backup and three reviewed SQL deployments on `berynx_construction_dev`. The pre-deployment PostgreSQL archive passed owner-only access, catalogue and full-read checks with SHA-256 recorded privately. A restoration was not performed. The three packages advanced the live database from `20261208083500_P1M11ApprovedWriteOffAndPermissions` to repository head `20261210114615_P1DirectSupplierReceipt`. The post-deploy read-only check confirmed expected columns, indexes, validated constraints, role grants, four existing tenants and zero assignments to the seven new roles. [Database status](../progress/PHASE-1-CHECKPOINT.md#active-phase-mode-checkpoint--10-december-2026) · [ADR-009 workflow](../../database/README.md)

Angular `/login` returned 200 and its `/health` proxy reached the local API with 200. The local API Swagger document lists the GST register and supplier payments. The API returned 401 for anonymous requests to supplier payments, supplier statements, the GST register and receivable ageing. The proxied GST register also returned 401. The migration reconciliation queries found zero discrepancies. Each new supplier invoice, settlement and direct-receipt population was empty, so transactional tie-out remains pending.

After the owner reported a sign-in error, the Development configuration audit identified missing JWT issuer, audience and signing key. The agent added the three settings in the existing private project User Secrets, preserved the PostgreSQL setting and restarted the verified local API process. The API health endpoint, Angular proxy health and Angular login page returned 200 after restart. Successful authentication still needs confirmation through the existing UAT account.

Normal password-reset email delivery is unconfigured in this workspace. At the owner's request, the existing loopback-only Development recovery option ran temporarily. Both requested UAT accounts returned `local-link` without exposing a password or reset URL in the evidence. The normal API resumed after seven minutes. The Angular proxy returned 200 and the recovery endpoint no longer returned a local link. Password submission and signed-in acceptance await owner confirmation. [Local recovery workflow](../../database/scripts/DEV-AUTH/README.md#test-forgot-password-without-email)

The owner authorized restoring the local Platform Admin allowlist entry for the confirmed platform UAT identity. The entry is stored in Development User Secrets. After restart, the signed-in Angular workspace successfully requested the platform tenant list, plan and module catalogue, and a tenant's licence, history and invitation details. Each request returned HTTP 200. An anonymous list request returned HTTP 401. This verifies the administration read paths. Persisted commercial and financial journeys remain pending.

The owner subsequently enabled the existing Development-only password recovery setting for ongoing local UAT. Both listeners were verified on loopback. The saved User Secrets flag loaded after restart, and the actual Angular proxy returned a one-time reset form for a confirmed local UAT account and no form for an unknown account. Passwords and reset URLs stayed outside the verification record.

| Area | Current implementation and verification boundary |
| --- | --- |
| Receivables | M16 ageing and the M15 overdue list use the same date-effective posted sources. The fixture covers historical ₹100 before a later ₹40 collection and current ₹60 after it, plus branch denial. Execution of the PostgreSQL fixture remains pending. The R-A01 owner filter stays open. |
| Reports | Report CSV requests from the workspace carry the displayed result fingerprint and report filters. If the recomputed authorized result differs, the API returns a conflict and the UI asks the user to rerun the report. Scheduled deliveries and other formats remain open. |
| Advance refund | A retry of the same authorized refund returns the original audited result. Changed instructions under the original key are rejected. Concurrent and persisted replay assertions are in the isolated PostgreSQL fixture. |
| GST | The e-invoice and e-way register uses recorded M10 posting data, existing GST access and view/export scope intersection, exact invoice links and filtered CSV. Filed-period enforcement across source posting, return export readiness and statutory portal/ledger acceptance remain open. |
| Crystal Glass | The release validation includes component budget checks and the reporting, refunds and GST regressions. Fixture browser evidence is recorded separately from signed-in database acceptance. |

| Current regression | Result |
| --- | --- |
| Angular production | `npm.cmd run build` passed. M04, M06, M02 and Company Setup remain over the component stylesheet warning threshold. |
| Angular tests | `npm.cmd test -- --runner-config .angular/supplier-invoice-vitest.config.mts` passed 132 tests across 38 files. |
| Database-independent API | The final Release run passed 56 API tests. The 27 cases requiring the disposable PostgreSQL configuration were skipped. |
| .NET unit regression | The final Release run passed all 244 tests with permission to set temporary Windows ACLs. A managed run was denied the ACL operation in one M18 document-storage fixture. |
| EF and deployed schema | `dotnet ef migrations has-pending-model-changes` reported that the model matches the migration snapshot. The live migration head matches the repository and all three deployment verifiers passed. |
| Whitespace | `git diff --check` and a direct scan of the new implementation and test files passed. |

The repository code changes above use existing EF mappings. The three previously prepared migrations have been applied on the authorized development database. [M07 invoice and settlement](../../database/scripts/P1-M07/README.md) · [Direct supplier receipt](../../database/scripts/P1-M07-M08-DIRECT-SUPPLY/README.md)

The working launch profile has no database password field. The committed launch profile at `HEAD` still contains a password value. The repository owner should treat that historical credential as exposed when assessing credential rotation and any Git history cleanup before distribution. No Git history operation was performed.

| Closure decision | Status | Open dependency |
| --- | --- | --- |
| Production-quality code | NOT READY | GST filing lock and return readiness, complete financial reconciliation, and remaining approved requirement coverage. |
| Technical verification | BLOCKED | Signed-in transaction and restart tests, and fixtures on the authorized disposable target. |
| Personal UAT readiness | BLOCKED | Confirm the named signed-in workspace and its approved role grants. |
| Business pilot | NOT READY | Representative multi-supplier and buyer-evidence scenarios, accounting and GST tie-outs, bank controls, and remaining approved pilot decisions. |
| Production deployment | NOT READY | Reviewed live migration state, verified recoverability, accepted security and provider checks, and owner release approval. |
| Freeze Phase 1 and begin Phase 2 | NOT READY | Complete and approve Phase 1 closure. |

## Continued Phase Mode

This pass adds source links for requester approvals, delivery schedules, customer receipts and credit/debit notes, rebuilds customer statement movement and opening balance from posted vouchers, adds current receivable ageing in Reports, and exports the GST booked purchase-tax register. Scoped GST review notes now follow the source invoice. The Angular production build reduced component stylesheet warnings from five to four. M19 is below the 4 kB warning threshold. [Requirement disposition](PHASE-1-REQUIREMENT-COVERAGE.md#continued-phase-mode) · [Owner actions](#owner-dependencies-for-phase-1-closure)

This work uses the existing schema, permissions and posting engines. Manual SQL applies only if the owner environment is behind an already documented migration. The authorized review fallback used the lead workflow after the specialist runs stopped, and this pass does not add independent specialist sign-off. Prior native project agent repository access limitations remain recorded. PostgreSQL and persistent browser acceptance are pending.

| Check | Evidence |
| --- | --- |
| .NET Release | The standalone solution build passed with zero warnings and errors. `dotnet test backend/Berynx.Construction360.slnx -c Release --no-restore -m:1 -p:BaseOutputPath=bin/Phase1Complete/` passed 238 NUnit unit tests and 54 database-independent integration tests. The 27 PostgreSQL cases were skipped with `BERYNX_TEST_POSTGRES` unset. |
| Angular production and components | `npm.cmd run build` and `npm.cmd test -- --runner-config .angular/supplier-invoice-vitest.config.mts` from `frontend/`. Final build passed with four style warnings. All 128 tests across 37 files passed. |
| Chrome fixture | The final production bundle passed source links, exact schedule selection, restricted access, statement and current ageing controls, and GST/report export handling at 1440×900 and 390×844. [Browser evidence and screenshots](PHASE-1-CRYSTAL-GLASS-UI.md#approval-and-receivables-source-links) |
| Offline EF and Git | The compiled EF model matches the latest migration snapshot. `git diff --check` passed. New source files also passed a direct trailing-whitespace check. |

## Phase Mode execution · 10 December 2026

The current checkout adds the M07 supplier statement and CSV for US-M07-08, fixes loss of save confirmation in the M02 roles register, verifies the M01 licence refresh retry, and adds exact accounting voucher, goods receipt and dispute activity links from Order 360. The supplier payment form gains Simple Mode guidance and clears verification when its evidence reference changes. A single router outlet keeps page initialization stable while the workspace shell appears. No schema or SQL changes apply to this increment. [Requirement coverage](PHASE-1-REQUIREMENT-COVERAGE.md) · [Supplier statement source and deployment](../modules/P1-M07.md#supplier-statement-and-csv--10-december-2026) · [Owner UAT runbook](#owner-phase-1-uat-runbook)

| Approved v2.3 sequence | Current disposition |
| --- | --- |
| DIF-P1-02 · Order 360 | Existing order projection and scoped source links plus exact M12 voucher/reversal, M07 receipt and M19 dispute activity. Approval, note, customer receipt and full dispute record drill-through and full scope-variant persistence remain open. |
| DIF-P1-04 · Delivery Reconciliation | Earlier isolated rehearsal reconciled 10 m³ loaded and 8 m³ verified, with the 2 m³ return reported separately. Explicit rejection quantity, exception ownership and representative multi-supplier persistent acceptance remain open. |
| DIF-P1-01 · Profit Leakage Control | Earlier isolated rehearsal reconciled ₹1,000 posted material cost and ₹1,600 posted sales excluding GST. Full direct-cost closure, remaining attribution and realized contribution remain open. |
| DIF-P1-03 · Owner Daily Briefing | Earlier isolated rehearsal advanced the trip from unverified to unbilled and cleared it after invoicing. Full receivables, approval scope and refresh tie-outs remain open. |
| DIF-P1-05 · Manual WhatsApp share | Quotation share exists with consent, expiry, revocation and Share opened audit. Private documents and statement links remain open. |
| DIF-P1-06 · Guided Simple Mode | Enquiry, quotation and supplier payment guidance exists. Wider forms, in-app preference editing and named workspace acceptance remain open. |

| Current verification | Result |
| --- | --- |
| .NET Release | Build passed. Final Release suite passed 219 NUnit unit tests and 47 database-independent API integration tests, including statement access and offline scoped SQL translation. The 27 environment-dependent integration tests were skipped with `BERYNX_TEST_POSTGRES` unset. |
| Angular production and components | Production build passed with five existing stylesheet warnings. The full suite passed 123 tests across 36 files. |
| Chrome and keyboard checks | Synthetic HTTP at 1440×900 and 390×844 exercised supplier-payment grant visibility, paging, reversals, exact CSV download, retry, keyboard dismissal and focus return. The mobile rows contained both amounts without overlap. Order 360 issued a single initial read for each exact linked record and denied missing grants before a detail request. [Browser evidence](PHASE-1-CRYSTAL-GLASS-UI.md#supplier-statement-and-save-feedback--10-december-2026) |
| EF and deployment | Offline migration snapshot comparison reported no model changes. Existing SQL packages apply only to lagging owner-managed environments. No deployment SQL or database connection was used for this increment. |

Authenticated PostgreSQL statement reconciliation, multi-tenant role acceptance, transaction persistence after restart and personal UAT remain pending in their authorized environments.

The owner-approved v2.4.1 direct-supply slice and prior signed-in evidence are recorded below. The pilot requires independent buyer evidence, owner-confirmed commercial and bank workflows, accountant-approved mappings and withholding policy for real data, statutory GST tie-out, provider and recovery acceptance, and release approval. Phase 2–5 remains deferred. [Approval and decision register](../decisions.md#v241-scope-and-operating-decisions) · [Implementation plan](../implementation-plan.md)

## Direct-supply rehearsal · 10 December 2026

The owner approved implementation and end-to-end testing of the corrected v2.4.1 scope. The RMC-P1B-09/10 slice uses an acknowledged purchase-order line for the supplier load and an independent, reviewed buyer record for billable quantity. The implementation and remaining pilot gates are recorded in [the M07 module record](../modules/P1-M07.md#direct-site-supplier-acknowledgement-and-transport) and [the controlled decision package](../decisions.md#v241-scope-and-operating-decisions).

- On `berynx_phase1_uat_test`, the guarded [SQL deployment](../../database/scripts/P1-M07-M08-DIRECT-SUPPLY/README.md) applied, verified, rolled back on an empty schema, and reapplied. A subsequent rollback was refused when direct-supply transaction history existed. In a rolled-back tenant seed rehearsal, the two M02 role templates resolved to five and six permissions with zero automatic user assignments. The shared development database was outside this run.
- The [signed-in PostgreSQL scenario](../../backend/tests/Berynx.IntegrationTests/DirectSupplyPersistenceTests.cs) starts from synthetic confirmed sales and approved purchase records. It records supplier confirmation, plans and drives a supplier load to site, posts its acknowledgement, matches and settles the supplier bill, and verifies that the builder invoice stays blocked. After separate buyer photo review, it posts the buyer invoice and applies a recorded customer receipt. The synthetic scanner supplies the test verdict. The existing secure storage and document review path handles the evidence.
- The expanded scenario passed on the manually migrated database. Two simultaneous pours competed for the same supplier quantity and only one reservation succeeded. Order 360 and Delivery Reconciliation reported 8 m³ verified and invoiced with the 2 m³ return and its reason. The authorized Profit Leakage view reconciled ₹1,000 posted material cost and ₹1,600 sales before GST. A branch-only editor could not read the whole-order cost view. The Owner Daily Briefing moved the delivery from unverified to unbilled, then cleared it after invoice posting.
- The fixture settled 10 m³ and billed 8 m³ after a 2 m³ return. The synthetic vouchers and GST workspace show ₹180 of booked purchase GST and ₹288 of outward GST. The M11 step uses the ordinary receipt posting workflow. Live bank verification, statutory GST reconciliation, and the approved pilot’s pre-post bank verification workflow still require their operating rules and evidence.
- Chrome at 1440 and 390 pixels verified the supplier commitment picker, required carrier and supplier acknowledgement fields, and the receipt’s arrived load picker against local HTTP fixtures. The browser also verified that rejected saves display an error inside the active drawer and re-enable retry. The signed-in API scenario covers actual persistence.
- The Release regression run passed 217 .NET unit cases and 71 integration cases with disposable PostgreSQL. The Angular production build passed with the five existing stylesheet budget warnings, and the Angular suite passed 115 cases across 33 files. Offline EF found no pending model changes, and the Git whitespace check passed.
- The final Release rerun again reported zero failed test cases and exited nonzero after an onboarding fixture cleanup timeout. All four onboarding persistence cases and their cleanup passed on an isolated retry with a longer test-only command timeout.

| Pilot criterion | Evidence and open coverage |
| --- | --- |
| AC-RMC-05/06 · Commitments and loads | Supplier confirmation, scoped commitment selection and competing reservations were verified. Dispatch can split loads and use separate scheduled pours. The representative multi-supplier and alternate-plant run remains open. |
| AC-RMC-07–09 · Independent evidence and billing | One persisted partial delivery demonstrated separate accepted supplier and buyer quantities, an authorized buyer review and a verified-quantity-only invoice. Replacement, correction and consolidated supplier-document cases remain open. |
| AC-RMC-10–12 · Supplier and customer settlement | Ordinary supported settlement, receipt allocation, and purchase and outward GST evidence were exercised. Pilot pre-post bank verification, live reconciliation, and finance sign-off remain open. |
| AC-RMC-13–20 · Controls and pilot exit | The existing provider-independent workflows and role model were reused. External delivery providers, representative operational volumes, recovery rehearsal and pilot acceptance still require their own evidence. |

## Supplier settlement and GST follow-up · 10 December 2026

Phase 1A now includes the approved supplier payment, advance application and authorized reversal paths through M07 and M12. The new M13 check flags currently unpaid matched bills older than 180 days for tax review. The payables balances use recorded gross allocations, while withholding and actual net cash or bank amounts are stored separately. Coverage and limits are in the [M07 module record](../modules/P1-M07.md) and [M13 module record](../modules/P1-M13.md).

- Executed the reviewed [M07 settlement deployment](../../database/scripts/P1-M07/08-supplier-settlement-deploy.sql) and its M07 supplier-invoice prerequisite on `berynx_phase1_uat_test`, on the isolated PostgreSQL instance at `127.0.0.1:55439`. The [verification script](../../database/scripts/P1-M07/09-supplier-settlement-verification.sql) returned migration head `20261210111409_P1M07SupplierSettlement`, six nullable columns, scoped indexes and the expected role templates. The empty rehearsal schema showed no voucher discrepancies.
- The disposable test database is `berynx_phase1_settlement_test`. Its fixture creates synthetic suppliers, branches and user accounts for settlement tests. Test withholding inputs apply only to the fixture. The shared `berynx_construction_dev` is outside this execution. A real tenant still needs its accountant’s category rules, authorization references, appropriate branch ledger mappings and effective permissions. Follow the [M07 setup and rollback instructions](../../database/scripts/P1-M07/README.md#supplier-settlement-upgrade).
- .NET Release and Angular production builds passed. Unit suites passed 217 .NET tests and 114 Angular tests. The full backend integration suite passed 70 cases with disposable PostgreSQL configured. It includes authenticated payment posting and reversal, duplicate protection, scoped branch denial, locked period rejection and persisted bill balances. Desktop and mobile [browser fixture checks](PHASE-1-CRYSTAL-GLASS-UI.md#supplier-payment-browser-verification--10-december-2026) passed. The Angular build retains five existing stylesheet budget warnings. Offline EF model consistency and Git whitespace checks passed.
- The final authenticated settlement-to-GST scenario passed on PostgreSQL. A synthetic ₹1,500 payment generated ₹30 withholding and ₹1,470 net. It allocated ₹1,000 to a bill and retained ₹500 as a supplier advance. Applying the advance in two steps settled the aged bill and cleared its GST review flag. The authorized reversal restored both bill balances and the review flag. Voucher line debits and credits netted to zero per ledger across the original and reversal.
- The [controlled v2.4.1 package](../decisions.md#v241-scope-and-operating-decisions) records the subsequent implementation approval and the operating decisions still open. Full signed-in browser acceptance with the owner’s workspace, statutory GST reconciliation and the remaining Phase 1A coverage remain open.

## Current execution checkpoint · 10 December 2026

**Status: Phase 1A in progress. Personal UAT readiness is open.** The current increment repairs the platform licence experience, provides the ordinary M07 supplier payables worklist, and shows booked M07/M12 purchase tax and reversals in M13. See [the execution register](PHASE-1-REQUIREMENT-COVERAGE.md#current-execution-register--10-december-2026), [integration map](PHASE-1-FRONTEND-BACKEND-INTEGRATION.md#current-integration-updates--10-december-2026) and [screen evidence](PHASE-1-CRYSTAL-GLASS-UI.md). The product owner and accountant decisions for Phase 1B are in the [controlled v2.4.1 package](../decisions.md#v241-scope-and-operating-decisions).

| Check | Current result |
| --- | --- |
| .NET Release | Build succeeded with zero warnings or errors using `dotnet build backend/Berynx.Construction360.slnx -c Release --no-restore -p:BaseOutputPath=bin/Phase1Execution/ -m:1`. |
| Unit test suite | 213 passed, 0 failed and 0 skipped. Includes offline Npgsql query translation and exact ageing boundaries. |
| API host tests | 36 passed, 0 failed and 0 skipped in liveness, financial anonymous denial and onboarding authority tests. Onboarding authority uses test claims before database access. Actual signed-in financial role checks remain pending. |
| Angular | Production build passed, with five component stylesheet budget warnings. The licence panel fits the existing budget. The test runner passed 113 tests across 32 files with 0 failures. |
| Browser fixture check | Desktop 1440 px and mobile 390 px passed on the three changed flows. Verified open/close/focus, local licence failure state, primary CTA contrast, responsive payables, PO source links, and signed GST evidence. The [fixture evidence](assets/phase-1-execution/checks.json) contains no live records. |
| Offline EF and manual SQL | `dotnet ef migrations has-pending-model-changes` found no drift. There are no new schema changes. Repository migration head remains `20261209080511_P1M07SupplierInvoicePosting`. If the owner’s environment is behind, follow [05 deploy, then 06 verification](../../database/scripts/P1-M07/README.md), with 07 guarded rollback separate. |
| PostgreSQL and security acceptance | 25 of 61 enumerated integration cases were outside the offline run and remain pending with `BERYNX_TEST_POSTGRES` unset. Deployed migration history, persistent signed-in UAT, restore and release sign-off remain unverified. No PostgreSQL connection was made in this increment. |

### Configured local UAT entry points

- Frontend is configured for [local sign-in on port 4200](http://localhost:4200/login) and the API for [local liveness on port 5000](http://localhost:5000/health). These are startup destinations. Use the [backend configuration and isolated test instructions](../../backend/README.md) and [Angular startup instructions](../../frontend/README.md).
- Confirm the migration head of the owner-managed persistent non-production database `berynx_construction_dev` through the existing manual verification workflow. The separate disposable `_test` database is for automated test schemas and destructive fixtures. Use the owner’s secure account provisioning for Platform Admin and the existing invitation workflow for Tenant Admin and restricted staff. Keep access credentials and connection strings in approved local secrets.
- Start with M01/M02 tenant creation, add-ons, expiry and activation. Exercise M03 site/supplier/permission views, then persist an ordinary M04–M14 end-to-end order and purchase path. Verify a posted and reversed supplier invoice in M07 and the two voucher periods in M13. Test roles in a separate tenant and confirm filtered dashboard/reports, secure evidence and disputes in M15–M19. The original [approved differentiator acceptance](../modules/P1-V2.3-DIFFERENTIATORS.md) remains in scope.
- Supplier settlement/TDS-aware posting and statutory GST reconciliation remain release blockers. Resume those with effective accountant-approved mappings and representative cases, then finish the remaining Phase 1A completion and the full persisted test matrix. Personal UAT, pilot business acceptance and production approval are distinct gates.

## Earlier verification and open journey evidence

Evidence comes from the current Angular routes, the module records, BRD v2.2 and the approved v2.3 addendum. Existing requirement-by-requirement mappings are in [Phase 1 requirement coverage](PHASE-1-REQUIREMENT-COVERAGE.md). Existing API and screen mappings are in [frontend/backend integration](PHASE-1-FRONTEND-BACKEND-INTEGRATION.md). Historical findings in those files require rechecking against the current checkout.

| Scope | Existing entry or dependency | Acceptance still open |
|---|---|---|
| M01–02 | /setup/platform, /setup/create, /setup/wizard, /login, /m02/* | Platform Admin creates tenant, resends/copies invitation, assigns licence, and verifies activation and effective access under restricted roles. |
| M03 | /m03/* | Live bank masking/deactivation, persisted context drawers, Customer 360 reconciliation and attributable profit. |
| M04–06 | /m04/enquiries, /m05/quotations, /m06/orders | Persist the full enquiry, accepted quote and order chain and reconcile quantities. |
| M07–09 | /m07/procurement, /m08/dispatch, /m09/challans | Verify GRN and three-way match, scanner-backed evidence and delivery-to-challan eligibility and corrections. |
| M10–12 | /m10/invoices, /m11/receipts, /m12/accounting | Reconcile invoice, receipt, credit, voucher and reversal flows. M11 approved no-GST write-off previously passed real development API verification. |
| M13–16 | /m13/gst, /m14/expenses, /m15/dashboard, /m16/reports | Tie registers, expenses, dashboard and exports to source transactions across role and branch scopes. |
| M17–19 | /m17/promotion, M18 shared evidence/import services, /m19/quality | Verify consent, supported imports, scanner and storage integration, and dispute-to-financial resolution. |
| DIF-P1-01 through DIF-P1-06 | Approved v2.3 addendum | Individually trace and verify profit leakage, Order 360, daily briefing, delivery reconciliation, manual WhatsApp share and Guided Simple Mode. The current checkpoint does not establish acceptance. |

The current landing page now uses the same M02 access endpoint used for navigation. Simulated financial and activity metrics were removed. The M15 dashboard link requires the module and view permission. The existing CSS tokens and color values were preserved.

Retain the Phase 2–5 boundaries in the [implementation plan](../implementation-plan.md) and approved [v2.3 addendum](../requirements/BRD_v2.3_MVP_Differentiation_Addendum.md). Pilot UAT and release approval remain open. The earlier isolated PostgreSQL run passed all 52 integration tests, including the 24 formerly pending cases. That result predates this checkpoint.

## Current persisted-data and route checks

A read-only check of localhost development PostgreSQL found 22 migration history entries through `20261208083500_P1M11ApprovedWriteOffAndPermissions`, two workspaces, and one receipt linked to a write-off voucher. This records persisted development fixtures. The fresh disposable test run is tracked separately from those records.

M03 routes now require the effective M03 entitlement. M04 and M05 routes require their respective effective entitlement and view permission, consistent with their primary sidebar entries and API read handlers. The Angular production build passed with stylesheet budget warnings. All 93 Angular tests passed on a lower-concurrency rerun after worker and test timeouts. This does not establish signed-in browser acceptance or completion of the role-by-role UAT guide.

## Local Client UAT continuation

Use the fixtures already saved in `berynx_construction_dev`: UAT Masonry Customer, UAT Test Sand, enquiry `ENQ-2026-000001`, and issued quotation `QT-2026-000001`. M04 capture and M05 issue were verified in the browser. The quotation was last observed as Sent. M06 requires Accepted for conversion. See [M04/M05 evidence](../modules/P1-M04-M05.md).

| Module | Remaining live acceptance evidence |
|---|---|
| M06 Sales Orders | Enable the M06 add-on for Local Client UAT and assign sales-order view, create, and confirm permissions. Create and reopen an order. Confirm an accepted quote converts once for the same retry key, with correct remaining quantities and updated enquiry status. |
| M07 Procurement | Create and approve a PO, post a GRN, match the supplier bill, and compare ordered, received, and billed quantities. |
| M08 Dispatch | Schedule the confirmed order and complete a trip with receiver evidence. Verify resource conflicts, permitted branch scope, and the delivery quantity. |
| M09 Challans | Confirm one challan is created from the completed trip and is eligible for billing. Verify the retry and correction paths. |
| M10 Invoicing | Post from the eligible challan. Compare quantities, GST, invoice number, and voucher. Verify the challan cannot be billed twice. |
| M11 Receivables | Post and allocate a receipt, reconcile in branch scope, and verify the write-off approval and voucher retry in the UAT tenant. |
| M12 Accounting | Trace posted transactions to balanced vouchers and ledgers. Verify period lock and reversal behavior. |
| M13 GST | Reconcile the tax register and exported values to the posted invoice. Verify exceptions and filing lock behavior. |
| M14 Expenses | Submit and approve an expense with evidence and trace its accounting effect. |
| M15 Dashboard | Reconcile dashboard values and drill-down totals to the source transactions within the permitted scope. |
| M16 Reports | Compare branch-filtered reports and exports to the same persisted transactions. |
| M17 Promotion | Verify audience consent, exclusions, and draft or scheduled campaign behavior. Record provider delivery evidence separately. |
| M18 Documents and imports | Exercise attachment and import entry points, preview validation, persistence, tenant scope, and configured storage/scanning. |
| M19 Quality and disputes | Trace a quality or dispute case through resolution and verify the financial effect where applicable. |

The source review corrected EF Core composition over atomic number allocation in M07, M09, and M10, and corrected the active-product request in M07 and M17. These changes require no migration. No new licence, permission assignment, or module acceptance was verified in this checkpoint.

## Owner Phase 1 UAT runbook

### Start the approved local workspace

1. Confirm the named non-production application database, verify its backup and migration history, and review the applicable packages with the database owner. Use the baseline [database index](../../database/README.md), [SaaS licensing package](../../database/scripts/SAAS-FOUNDATION/README.md), [Phase 1 deployment order](../../database/scripts/PHASE-1-DEPLOYMENT-ORDER.md) and [December schema alignment](../../database/scripts/P1-M11-M17-M18-M19-ALIGNMENT/README.md) for prerequisites. The module packages govern later migrations. Resolve overlap between the combined foundation and individual schema scripts before applying either.
2. From a verified `20261208083500_P1M11ApprovedWriteOffAndPermissions` baseline, the owner manually runs M07 invoice deploy **05**, invoice verification **06**, settlement deploy **08** and settlement verification **09**, in that order. Where the direct-supply slice is in scope, verify the resulting settlement head, then run direct-supply deploy **01** and verification **05**. Match the application build to the resulting schema. M07 **07** and **10** and direct-supply **99** are separate, guarded rollback actions. After posting, correct transactions through the approved application reversal flow. [M07 SQL and grants](../../database/scripts/P1-M07/README.md) · [Direct-supply SQL and grants](../../database/scripts/P1-M07-M08-DIRECT-SUPPLY/README.md)
3. In the owner’s Development API terminal, load the approved PostgreSQL and JWT configuration from local secret storage. For a new local Platform Admin fixture, follow the guarded `DEV-AUTH` seed and interactive Identity provisioning instructions after verified M01–M03 prerequisites. Start the API with the provisioned platform identity ID in trusted server configuration. Keep passwords and activation URLs out of UAT records. [API configuration](../../backend/README.md) · [Guarded local account provisioning](../../database/scripts/DEV-AUTH/README.md)
4. From the repository root run `dotnet run --project backend/src/Berynx.Api --urls http://localhost:5000`. In a separate terminal start Angular with `npm.cmd --prefix frontend start` after installing the locked dependencies. Check API liveness and open local sign-in. Angular proxies `/api` and `/health` to port 5000. Liveness confirms the host starts. [API health](http://localhost:5000/health) · [Sign-in](http://localhost:4200/login) · [Angular startup](../../frontend/README.md) · [Proxy configuration](../../frontend/proxy.conf.json)

### Platform and client access journey

- **M01 · Platform Admin.** In **Plans and modules** (`/setup/plans`), create or verify a test plan. In **Platform tenants** (`/setup/platform`), choose **Create tenant** (`/setup/create`), complete Company details, Module access, and Review and create. Verify Back retains the draft. Reopen the new tenant with **View licence**. Check Overview quotas and invitations, **Save plan and entitlements** on Plan, Activate and approved status transitions on Lifecycle, and one correct actor, timestamp and reason per change on History. Reopen the panel after saving to confirm persistence. Check one-click feedback, retry after a failed save, and focus returning to **View licence** on close. [M01 workflow](../modules/P1-M01.md#platform-invitations-and-module-licences)
- **M01/M02 · First and restricted client users.** Activate through the existing invitation flow. For an explicitly enabled loopback Development run, **Copy activation link** on the licence Overview uses `Onboarding__EnableLocalInvitationCopy=true`. The recipient privately sets their password and completes MFA when required. Sign in as Tenant Admin and finish `/setup/wizard`, including Company setup (`/setup/company`), Branches and plants (`/setup/locations`), approved numbering (`/setup/numbering`) and applicable opening balances (`/setup/openings`). Confirm each sidebar selection and heading focus. In `/m02/users` and `/m02/roles`, invite restricted staff and assign approved grants by branch, plant or own scope. Test `/m02/approvals`, `/m02/audit` and `/m02/profile` with the relevant roles. Confirm the restricted user sees business permission names and only licensed, granted actions and records. Test against a different branch and a separate tenant, including a saved source link. [Activation and roles](../modules/P1-M02.md) · [Routed controls](../../frontend/src/app/app.routes.ts)

### Local UAT accounts and access checks

Start each persona at [local sign-in](http://localhost:4200/login) and verify the selected workspace before entering a transaction. Use a separate browser profile or sign out between roles. The platform and client emails are the existing owner UAT identities. The eight remaining accounts were provisioned on 11 December 2026 and all signed in through the real Angular proxy. Each received 403 from the platform tenant list. Sales enquiries, Sales Orders and Receipts returned 200 under their intended roles. The tenant reported seven enabled modules. Procurement, Dispatch, Challans, Invoices, Accounting, GST and Quality returned 403 on checked routes while their modules were disabled. Check required module entitlements and available user seats in [Platform tenants](http://localhost:4200/setup/platform). [Development fixtures](../../database/scripts/DEV-AUTH/README.md#secure-local-identity-provisioning) · [Tenant access rules](../modules/P1-M02.md)

| Sign-in email | UAT role and starting screens | Positive and negative checks |
| --- | --- | --- |
| `platform.uat@berynx.local` | Platform Admin · [Plans and modules](http://localhost:4200/setup/plans), [Platform tenants](http://localhost:4200/setup/platform) | Verify the UAT tenant licence, audit and first-admin invitation. The signed-in platform reads are recorded above. Test finance actions with the assigned tenant finance account. |
| `client.uat@berynx.local` | Tenant Admin · [Onboarding](http://localhost:4200/setup/wizard), [Company setup](http://localhost:4200/setup/company), [Branches and plants](http://localhost:4200/setup/locations), [Users](http://localhost:4200/m02/users), [Roles and permissions](http://localhost:4200/m02/roles) | Verify the tenant settings, effective module access and role assignments. Confirm the tenant identity is denied the platform tenant list. |
| `sales.manager@berynx.local` | Sales · M03–M06, M17 · [Customers](http://localhost:4200/m03/customers), [Enquiries](http://localhost:4200/m04/enquiries), [Quotations](http://localhost:4200/m05/quotations), [Sales orders](http://localhost:4200/m06/orders), [Promotion and catalogue](http://localhost:4200/m17/promotion) | Carry the same customer and order reference through the sale. Check the M17 route has its catalogue grant and entitlement. Verify that a sales role without the cost grant sees masked Order 360 costs. |
| `procurement.manager@berynx.local` | Procurement · M07 · [Procurement](http://localhost:4200/m07/procurement) | Create or reopen the purchase order and record the matched goods receipt. Verify supplier payment posting and reversal require their separate finance grants. |
| `fleet.manager@berynx.local` | Dispatch · M08/M09 · [Dispatch board](http://localhost:4200/m08/dispatch), [Delivery challans](http://localhost:4200/m09/challans) | Complete the trip and confirm linked challan quantities. Hand off receiver evidence to the independent reviewer. Use the restricted reader account to check cross-branch denial. |
| `billing.uat@berynx.local` | Billing and entry · M10/M11/M14 · [Invoices](http://localhost:4200/m10/invoices), [Receivables](http://localhost:4200/m11/receipts), [Expenses](http://localhost:4200/m14/expenses) | Invoice eligible deliveries, enter and allocate a receipt where authorized, and submit an expense. Verify expense approval and posting controls require their assigned grants. |
| `accountant@berynx.local` | Finance and management reporting · M12/M13/M15/M16 · [Accounting](http://localhost:4200/m12/accounting), [GST workspace](http://localhost:4200/m13/gst), [Dashboard](http://localhost:4200/m15/dashboard), [Reports](http://localhost:4200/m16/reports) | Tie posted records to vouchers and reports in the assigned scope. Verify report-only access from effective grants before using this identity for negative write checks. Test export only where granted. |
| `finance.controller@berynx.local` | Finance posting and secure evidence · M07/M12–M14/M18 · [Procurement](http://localhost:4200/m07/procurement), [Accounting](http://localhost:4200/m12/accounting), [GST workspace](http://localhost:4200/m13/gst), [Expenses](http://localhost:4200/m14/expenses), [Dispatch evidence](http://localhost:4200/m08/dispatch), [Opening balances](http://localhost:4200/setup/openings) | Reconcile the supplier settlement and authorized reversal. Check locked-period rejection. M18 uses the host workflow's grants and configured private storage and scanner. Opening balances also requires tenant-admin or accounts authority. |
| `quality.uat@berynx.local` | Independent evidence reviewer and Quality · M08/M19 · [Dispatch board](http://localhost:4200/m08/dispatch), [Quality and disputes](http://localhost:4200/m19/quality) | Verify or reject the fleet persona's evidence with the review grant, then verify sample and dispute access separately. The Order 360 dispute activity link requires dispute-view rights and scope for that specific record. |
| `read.only@berynx.local` | Restricted view · [Workspace](http://localhost:4200/) and one explicitly granted module | Confirm the granted view loads. Open a copied URL for a different branch or tenant and verify scoped data is unavailable. Check cost visibility, write actions and financial exports against assigned grants. |

Use the existing authorized member if the email is already active. Create any approved missing tenant role in **Roles and permissions**, assign the documented module actions and scope, then use **Send invitation** in **Users**. A queued invitation is pending until the recipient privately activates it and signs in. The Development copy-link control applies to the first administrator. Ordinary staff invitations need their configured delivery route or the documented guarded fixture where the email is supported. The Development password reset is for already confirmed accounts. Complete MFA where required and record only account email, tenant, effective role and scope, and verified or pending status. [Staff invitations and MFA](../modules/P1-M02.md) · [Development account process](../../database/scripts/DEV-AUTH/README.md)

For the access acceptance cases, compare one authorized record with a synthetic record in a different branch and one in a separately authorized tenant. Test list, exact-link and export access with the restricted account. While its session remains open, revoke only the temporary UAT cost or branch grant and verify the next request denies the restricted data. Record the response and affected document IDs with the evidence. [BRD v2.2 access acceptance cases GAT-01 and GAT-04](../requirements/BRD_v2.2.md#162-global-acceptance-and-test-matrix)

### Client transaction journey

Use one synthetic enquiry-to-cash reference set and its linked procurement records. Save and reopen each record before moving to its dependent step. At M06–M10, include one partial delivery and verify that an equivalent retry creates no duplicate posting. Use accounts and approving roles consistent with the tenant’s configuration. [Phase 1 coverage](PHASE-1-REQUIREMENT-COVERAGE.md) · [Screen and API map](PHASE-1-FRONTEND-BACKEND-INTEGRATION.md)

| Module and entry | Owner action and expected evidence |
| --- | --- |
| M03 · `/m03/customers`, `/m03/sites`, `/m03/suppliers`, `/m03/products` | Prepare scoped customer/site, supplier/plant, product, UOM and commercial setup. Verify contact consent, masked supplier bank access and the subsequent `/m03/customer-360` links. |
| M04 · `/m04/enquiries` | Use **New enquiry**, record the site and requirement, and follow the quotation handoff. Retain the enquiry reference. |
| M05 · `/m05/quotations` | Review the enquiry-based quote, validate price and tax snapshots, issue it, then record acceptance in the supported quotation response flow. Verify the accepted source can convert to an order. |
| M06 · `/m06/orders` | Convert the accepted quote and choose **Confirm order**. Resolve any required approval with a separate approver. Verify order quantities, frozen commercial terms and the source enquiry/quote. |
| M07 · `/m07/procurement` | Use **New purchase order**, approve, post a goods receipt and match the supplier bill. Compare ordered, received, billed and attributable quantities. In **Supplier payments**, preview approved withholding, post a partial payment, retain and apply an advance, then test an authorized reversal. Reconcile **Supplier payables** and **Supplier statement** with the voucher and **Download CSV** for the selected supplier, branch and dates. Use only accountant-confirmed mappings and policy. [M07 controls](../modules/P1-M07.md) |
| M08 · `/m08/dispatch` | Schedule confirmed demand, allocate vehicle and driver, progress the trip and complete it with clean evidence. In **Review evidence**, verify with an independent supervisor. Confirm a rejected or pending item stays ineligible for billing. |
| M09 · `/m09/challans` | Open the challan generated from the trip. Confirm the delivered and verified quantities, evidence, and billing eligibility. Exercise the authorized correction on a separate fixture. |
| M10 · `/m10/invoices` | Draft from an eligible challan and choose **Post invoice**. Check quantity, tax snapshot, number and voucher. Repeat selection to confirm the posted quantity cannot be billed twice. |
| M11 · `/m11/receipts` | Record and post a customer receipt against selected **Posted invoices**. In **Customer statement**, choose the branch, customer and period. Verify opening plus debit less credit equals closing. Put the refund or reversal in a later period and reconcile both periods to the linked vouchers. Compare current ageing independently, including an unallocated advance. |
| M12 · `/m12/accounting` | Open **Posted vouchers** and the ledger for the supplier bill, settlement, invoice, receipt and expense. Reconcile debit/credit and source references, then verify locked-period rejection and authorized reversal behavior. |
| M13 · `/m13/gst` | Choose the period, **Re-check**, and compare sales tax and **Supplier bill postings**, signed reversals and the **Unpaid purchase tax review** against M07/M10/M12. Compare **Download booked register CSV** with the registered postings and verify an out-of-branch exception note stays unavailable. Filing and statutory reconciliation require the accountant’s evidence. |
| M14 · `/m14/expenses` | Record a referenced expense, approve it and choose **Post to books**. Trace the expense and permitted attachments to the voucher and linked transaction. |
| M15 · `/m15/dashboard` | Filter the workspace to the transaction period. Follow source links under the authorized scope and reconcile the counts and values with posted records. |
| M16 · `/m16/reports` | Select **Receivable ageing** and choose an as-of date, branch, customer or ageing bucket. Verify an earlier date excludes a later receipt, then compare the current balance with Receivables. Open the source invoice and select **Export CSV (audited)**. Change a draft filter and verify the export retains the displayed criteria. Post an authorized change to a UAT source and verify the stale export asks for a rerun. Check the successful export audit entry. |
| M17 · `/m17/promotion` | Verify **Catalogue** publication and **Consent records** opt-in and opt-out. Confirm public output contains only authorized published items. Keep provider campaigns and delivery as separate acceptance items. |
| M18 · `/m08/dispatch` and `/setup/openings` | Upload and review scoped evidence through dispatch, including quarantine/retry and access audit. Verify supported setup import preview, correction and persistence through Opening balances. Check configured private storage and scanner behavior in the owner environment. [Secure evidence configuration](../modules/P1-M18.md) |
| M19 · `/m19/quality` | In **Samples & tests**, register a sample from a completed delivery and record a result against approved criteria. Open **Disputes**, record the resolution evidence, and trace any invoice hold. Keep financial resolution pending until its authorized posting path passes. |

For the approved v2.4.1 direct-supply slice, repeat M06–M13 with an acknowledged supplier commitment, supplier-arranged load, and a direct-site supplier acknowledgement linked to the arrival. Verify procurement can match the supplier bill while customer billing remains blocked until independent buyer evidence is verified. Reconcile returned quantities, actual billed quantities and the two settlement sides separately. Record the representative multi-supplier run, pilot bank verification and accountant sign-off as pending until independently demonstrated. [Direct-supply rehearsal](#direct-supply-rehearsal--10-december-2026) · [Approved pilot decisions](../decisions.md#v241-scope-and-operating-decisions)

### Approved v2.3 differentiators in dependency order

Use the ordinary persisted transaction chain first. Enable the designated tenant through the documented server opt-ins and exercise the existing grants with both permitted and restricted roles. [Approved order](../implementation-plan.md#approved-implementation-order) · [Pilot configuration, scope and acceptance](../modules/P1-V2.3-DIFFERENTIATORS.md)

| Sequence and control | Expected evidence |
| --- | --- |
| 1 · DIF-P1-02 · **Order 360** on `/m06/orders` | Reconcile linked records and partial quantities, open permitted sources and return to the same filtered order list. Check masked cost and scoped links. |
| 2 · DIF-P1-04 · Delivery Reconciliation in Order 360 | Reconcile dispatched, accepted, returned and invoiced quantities against independently verified evidence and corrections. Confirm ineligible quantities remain blocked. |
| 3 · DIF-P1-01 · Cost and margin in Order 360 | Compare frozen estimates, commitments and posted cost and revenue records excluding GST. Verify matched costs are counted once and absent costs remain Unknown. |
| 4 · DIF-P1-03 · **Owner daily briefing** on `/m15/dashboard` | Follow the scoped approval, unverified delivery, unbilled and receivables actions. Confirm source changes update the briefing and keep unknown coverage distinct. |
| 5 · DIF-P1-05 · **Share via WhatsApp** in an issued M05 quotation | Confirm consent, the revocable and expiring link, and the **Share opened** audit. Exercise revocation and denied consent with test recipients. |
| 6 · DIF-P1-06 · **Simple mode** in M04 and M05 entry | Toggle the mode while editing a draft. Compare field validation, permissions, saved draft and final outcome between modes. |

### Evidence and completion gates

Record the build, authorized environment, migration head, tenant and roles, date, source document IDs, expected and observed results, and the outcome for each row. Include linked vouchers and exported totals for finance. Capture responsive and keyboard behavior at desktop and phone widths, including success, error and retry states. Use redacted screenshots and audit references. Keep owner-witnessed browser UAT, automated PostgreSQL results, provider verification and product or accountant approval distinct.

**Pending for owner acceptance.** Repeat the persisted journeys in the named, approved application environment. Run database-backed automated checks only with the owner-authorized `BERYNX_TEST_POSTGRES` value for a separate disposable localhost database ending in `_test`. Record the run and initial schema details with the results. Earlier isolated runs cover their recorded scenarios. The remaining branch and tenant variants, external provider checks, complete GST tie-out and unresolved Phase 1 coverage stay pending until their own evidence exists. [Backend test instructions](../../backend/README.md#tests) · [Phase 1 acceptance criteria](../requirements/BRD_v2.2.md#126-phase-gates)

### Owner dependencies for Phase 1 closure

1. **Authorize the disposable regression environment.** Reuse an existing authorized loopback PostgreSQL database ending in `_test` with a test role permitted to create and drop its isolated fixture schemas there. If none exists, obtain explicit approval before creating one. In the test shell, load its connection string under `BERYNX_TEST_POSTGRES` from approved secret storage. From repository root run the command below. Record passed, failed and skipped counts, and remove the variable from that shell when complete. [Database test configuration](../../backend/README.md#tests)

   ```powershell
   dotnet test backend/tests/Berynx.IntegrationTests/Berynx.IntegrationTests.csproj -c Release
   Remove-Item Env:BERYNX_TEST_POSTGRES
   ```

2. **Verify and apply owner-managed SQL where the named UAT database is behind.** Confirm the migration head, file prerequisites and backup in the deployment index. Use the reviewed files from step 2 under **Start the approved local workspace** in that order. An example for the documented Dec 8 starting head is below. Use the owner-configured `PGSERVICE` for the approved database and the approved password source. Keep the package rollback files separate. [Deployment index](../../database/scripts/PHASE-1-DEPLOYMENT-ORDER.md) · [Supplier settlement deployment](../../database/scripts/P1-M07/README.md) · [Direct-supply deployment](../../database/scripts/P1-M07-M08-DIRECT-SUPPLY/README.md)

   ```powershell
   psql --no-psqlrc --set ON_ERROR_STOP=1 --file database/scripts/P1-M07/05-supplier-invoice-deploy.sql
   psql --no-psqlrc --set ON_ERROR_STOP=1 --file database/scripts/P1-M07/06-supplier-invoice-verification.sql
   psql --no-psqlrc --set ON_ERROR_STOP=1 --file database/scripts/P1-M07/08-supplier-settlement-deploy.sql
   psql --no-psqlrc --set ON_ERROR_STOP=1 --file database/scripts/P1-M07/09-supplier-settlement-verification.sql
   psql --no-psqlrc --set ON_ERROR_STOP=1 --file database/scripts/P1-M07-M08-DIRECT-SUPPLY/01-deploy.sql
   psql --no-psqlrc --set ON_ERROR_STOP=1 --file database/scripts/P1-M07-M08-DIRECT-SUPPLY/05-verification.sql
   ```

3. **Run persistent UAT in the approved workspace.** Use `127.0.0.1:5432/berynx_construction_dev`, the loopback application URLs and the existing approved UAT tenant and role assignments. Use the guarded Development tool and normal invitations if the required identities are missing. Keep credentials and activation links in owner-managed storage. Enable an approved private document root and a reachable configured scanner for signed delivery evidence. Configure approved email only for actual invitation/delivery acceptance. Keep paid AI and messaging disabled for the provider-off run. Confirm restore coverage for the database, private documents and key ring before the recovery rehearsal. [Provisioning](../../database/scripts/DEV-AUTH/README.md) · [Document and scanner settings](../modules/P1-M18.md#providers-and-configuration)
4. **Obtain finance and product decisions.** Record effective branch and GST registration mappings, supporting documents and authorized withholding categories, bases, thresholds and treatment. Provide reconciled supplier/customer examples including partial allocation, advances, reversal and filtered balances, and GST/ITC/RCM tie-out. Submit the signed commercial, independent site evidence, bank-verification, private share, automation, volume and pilot exit decisions against their OD-RMC IDs. [Decision register](../decisions.md#v241-scope-and-operating-decisions)
