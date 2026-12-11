# Phase 1 BRD requirement coverage

## Small-business foundation enhancement

The owner authorized implementation across the existing Phase 1 foundation. The baseline below uses the existing M01, M02, M03 and M18 permissions and services. Signed-in, persistent acceptance is tracked in the finalization checkpoint. [Operating decisions](../decisions.md#phase-1-small-business-foundation)

| Requirement | Existing coverage and open acceptance |
| --- | --- |
| One Company Admin | First company invitation assigns the existing Tenant Admin role. Verify every entitled M00–M19 workflow using that account, including branch limits, module licences and the independent actions that require a second authorized user. |
| Contextual masters | M04 retains its existing creation drawer. Direct M05 quotations and M06 sales orders and the M07 purchase order form now use the shared M03 drawer. Verify draft retention, selection and permissions in the signed-in transaction flows. |
| Templates and initial import | Fourteen M03 types have individual Excel and CSV templates and participate in the consolidated workbook. M07 offers have a separate branch-scoped Excel workflow. See the inventory for authorization and remaining coverage. |
| Export, edit and re-import | M03 has version-bound workbooks for product names and quality references, and payment-term names and due days. M07 has a separate scoped offer workbook. Signed-in persistence and coverage of the other masters remain open. |
| Import and onboarding centre | M01 has onboarding and the opening balance workflow. M03 offers recent batches and row-error downloads. The initial setup workspace and API have source paths for a single workbook preview and confirmation in sheet dependency order. Verify signed-in workflow, atomicity and retry in PostgreSQL. Phased expansion and a unified onboarding entry point remain open. |
| Numbering | M01 has numbering configuration and a posting allocator. Other modules also use document-specific counters. Inventory each reference, scope and lifecycle before extending common allocation and configuration. Verify concurrent allocation and preservation of issued numbers. |
| Approval policies | M02 supports levels and independent approvals. Existing M14 expense categories use an optional threshold. M07 purchase-order release currently requires an approved request. Classify eligible actions before adding policy controls for single-owner or multi-level operation. |
| Release evidence | New company onboarding, persisted master import and edit, concurrency, the standard and approved RMC journeys, approval matrices and readiness remain open. |

### Master workbook coverage

The inventory covers 25 existing record types mapped to the enhancement across M01, M03, M07 and M14. Customers, suppliers and transporters are counted by role because their import contracts differ. Company locations and supplier plants are counted separately. Price list headers and lines have different parent and reference data. Product categories and specifications are attributes on products. Supplier-product mappings are represented by offers. Quality configuration remains an open applicability item. Dedicated financial, identity and administrative workflows are listed below the count.

Source inspection confirmed individual creation workbooks for 15 of the 25 mapped types, including the separate M07 supplier offers workbook. Fourteen are in the single-submit setup workbook. Two M03 types and one M07 type have a scoped workbook export and update path. Earlier reports of eight and ten described intermediate M03 template counts. Ten was the M03 catalogue before the four fleet templates were wired in. No type has complete current signed-in acceptance. [Import API](../../backend/src/Berynx.Api/Masters/CommercialImportEndpoints.cs) · [Template and initial sheet definitions](../../backend/src/Berynx.Application/Masters/Queries/FleetCommercialQueries.cs) · [Supplier offer workbook](../../backend/src/Berynx.Api/Procurement/SupplierOfferWorkbookEndpoints.cs)

| Existing record or configuration | Current workbook workflow | Authority and open work |
| --- | --- | --- |
| Customers | Individual and initial create workbook | Scoped export and version-bound editing remain open. Preserve credit controls. |
| Suppliers | Individual and initial create workbook | Scoped export and version-bound editing remain open. Bank data uses its dedicated masked and audited workflow. |
| Transporters | Individual and consolidated create workbook | Match existing transporter parties by business identifiers. Scoped export and controlled edits remain open. |
| Customer sites | Individual and initial create workbook | Excel accepts customer GSTIN or unambiguous name and optional branch name. The legacy CSV template uses customer and branch IDs. |
| Contacts | Individual and initial create workbook | Resolve the party and optional site. Verify ambiguous links, scope and duplicates. Contact consent stays in its dedicated workflow. |
| Supplier plants | Individual and initial create workbook | Resolve supplier and applicable branch. Verify linked import, duplicates and guarded undo. |
| Products | Individual and initial create workbook. Separate export and re-import for name and quality reference. | An omitted product code is generated by the shared server allocator. Confirm concurrent creation, scoped access, audit, retry and undo in PostgreSQL. |
| Product categories | Product attribute and optional category-specific attributes in the product workbook | No standalone category master or worksheet. Category tax overrides have separate records. |
| Units | Individual and initial create workbook | Import units before conversions and products. Scoped export and version-bound updates remain open. |
| Unit conversions | Individual and initial create workbook | Verify active-unit lookups, reversed-pair duplicates and reference-protected undo. |
| Payment terms | Individual and initial create workbook. Separate version-bound export and re-import. | Controlled name and due-day edits preserve ledger mappings and identifiers. Verify signed-in update, stale row rejection and guarded undo. |
| Charge types | Individual and initial create workbook | Existing codes are skipped. Ledger mappings remain in their dedicated workflow. |
| Tax rates | Manual M03 configuration | Workbook support requires effective-date and overlap validation. |
| Category tax overrides | Manual M03 configuration | Workbook support requires product/category resolution and preservation of tax authority and history. |
| Price list headers | Manual M03 configuration | Workbook support requires scope and effective-date controls. |
| Price list lines | Manual M03 configuration | Resolve authorized price list and product and preserve cost visibility. |
| RMC rate cards | Manual M03 configuration | Preserve authorized product and plant scope, effective dates and rate controls. |
| Vehicles | Individual and consolidated create workbook | Resolve an active transporter and capacity unit. Scoped export and controlled edits remain open. |
| Drivers | Individual and consolidated create workbook | Resolve vehicle registration and guard licence information. Scoped export and controlled edits remain open. |
| Equipment | Individual and consolidated create workbook | Resolve the optional owner and capacity unit. Scoped export and controlled edits remain open. |
| Company profile | M01 company setup | Profile onboarding stays in the existing company workflow. No general create workbook. |
| GST registrations | M01 company setup | Registration and statutory validation remain in the existing setup workflow. |
| Branches | M01 company setup | Configure branches before branch-dependent imports. Branch workbook remains open. |
| Company plants | M01 company setup | Company locations retain their setup validation. The worksheet for supplier plants does not establish company location coverage. |
| Supplier offers and product mappings | Separate M07 branch-scoped workbook for scoped export, preview and confirmation | Verify persisted offer updates, effective rates and usage in comparison and PO. Consolidation requires an M07 application service that preserves branch and cost authority under the setup transaction. |
| Expense categories | Dedicated M14 category workflow | Bulk create, scoped export and controlled editing remain open. Preserve ledger mappings and configured approvals. |
| Company bank/cash and supplier bank accounts | Dedicated M01 setup and M03 account workflows | Workbook access requires explicit financial permissions and masking where applicable. |
| Opening balances | Dedicated M01 opening workbook and accounting workflow | Bill-wise opening records require reconciliation, review and cutover locking. |
| User identity, roles and approval rules | Dedicated M02 workflows | Existing authorization, independent approval and audit apply to any future workbook access. |
| Ledger accounts, mappings and module-specific configuration | Dedicated module workflows | Track eligible fields separately. Financial controls, permissions and history govern workbooks for sensitive records. |

### Existing number allocation paths

| Modules | Allocator found in the current implementation | Outstanding coverage |
| --- | --- | --- |
| M01 company setup | Company Setup stores document patterns by branch. New branches receive distinct built-in series. | Verify with more than one branch and retained historical references. |
| M03 masters | Applicable records use server-generated internal UUIDs. Some existing business keys, including product code and unit code, are entered separately. | Define and verify generated business-reference coverage for masters under the common settings. |
| M04 enquiries, M05 quotations and M06 sales orders | A shared transactional allocator uses the existing M04 counter table with document code and calendar-year scope. | Verify each allocation event, concurrent issuance and failure rollback. Reconcile existing series to the common settings before changing counter scope or format. |
| M07 procurement | Purchase orders and goods receipts use the procurement allocator. | Verify branch and year scope, supplier external references and historical numbers in the complete purchase journey. |
| M09 challans, M10 invoices and M11 receivables | Their write paths use the M09 counter table with branch, document and financial year. | Verify configured sequences, posting concurrency, voids and retention of issued references. |
| M12 vouchers | The posting engine uses the voucher counter and retains the legacy high-water mark. | Confirm isolation and replay under PostgreSQL. |

Allocation across dispatch, expenses, documents and other applicable records still needs individual source-to-persistence traceability. The matrix records the allocator found for the listed paths and the acceptance still due.

## Current closure baselines

The v2.2 baseline contains 172 distinct module stories and 162 module business rules across M01–M19. The module matrix records each module's disposition. A phase-wide completion percentage requires individual classifications for all 334 IDs. Release verification also requires the 16 NFRs, ten global acceptance checks and signed-in persisted workflow evidence. [Master BRD](../requirements/BRD_v2.2.md) · [Current verification checkpoint](PHASE-1-FINALIZATION-CHECKPOINT.md#database-synchronization-and-current-closure)

| Module | Stories | Rules | Stories and rules |
| --- | ---: | ---: | ---: |
| M01 Tenant and onboarding | 8 | 5 | 13 |
| M02 Identity and access | 8 | 5 | 13 |
| M03 Master data | 13 | 10 | 23 |
| M04 Enquiries | 8 | 6 | 14 |
| M05 Quotations | 9 | 7 | 16 |
| M06 Sales orders | 8 | 7 | 15 |
| M07 Procurement and settlement | 11 | 12 | 23 |
| M08 Dispatch and deliveries | 13 | 16 | 29 |
| M09 Delivery challans | 5 | 5 | 10 |
| M10 Sales invoicing | 13 | 15 | 28 |
| M11 Receivables and collections | 15 | 14 | 29 |
| M12 Accounting | 10 | 11 | 21 |
| M13 GST | 8 | 10 | 18 |
| M14 Expenses and other income | 9 | 11 | 20 |
| M15 Dashboard | 6 | 4 | 10 |
| M16 Reports | 7 | 6 | 13 |
| M17 Promotion and catalogue | 8 | 7 | 15 |
| M18 Cross-cutting services | 8 | 6 | 14 |
| M19 Quality and disputes | 5 | 5 | 10 |
| **Total** | **172** | **162** | **334** |

The v2.3 acceptance matrix records **8 of 17 (47.06%)** criteria implemented and **9 of 17** partially implemented. **0 of 17 (0%)** have complete current release verification. The earlier direct-supply rehearsal provides partial acceptance evidence for four differentiators. These percentages use the acceptance criteria as the denominator. The v2.4 crosswalk contains 30 proposed requirements, eight pilot NFRs and 20 pilot acceptance criteria. The recorded corrected RMC-P1B-09/10 slice is the approved v2.4.1 implementation scope. [v2.3 acceptance matrix](../modules/P1-V2.3-DIFFERENTIATORS.md) · [v2.4/v2.4.1 scope decisions](../decisions.md#v241-scope-and-operating-decisions)

| BRD trace | Current change | Remaining acceptance |
| --- | --- | --- |
| R-P03 and BR-M16-03 | Goods received not billed derives as-of quantities from accepted M07 receipt lines and exact purchase voucher links. Reports offers supplier, product and age filters, GRN drill-through and an audited CSV under whole-branch and cost access. [Module evidence](../modules/P1-M16.md) | Verify partial bills, subsequent reversals, restricted roles and retained CSV audit using authorized persisted records. |
| BR-M13-01/02/06, US-M13-01/02/03 | The workspace, filing control and internal GSTR-1 extract share voucher-dated outward movements. An invoice, credit note, debit note and each linked reversal carry independent signed values and exact voucher evidence. [GST reconciliation](../modules/P1-M13.md#date-effective-outward-reconciliation--11-december-2026) | Run persisted multi-period and branch-scope reconciliation, confirm amounts against the output GST ledgers, and obtain tenant CA acceptance of statutory return treatment. |
| R-A01 and BR-M16-01, BR-M15-01 | Ageing uses posted invoices and exact allocated receipts, notes, write-offs and their dated reversals. The owner briefing uses the same source for overdue invoices. [Ageing query](../../backend/src/Berynx.Infrastructure/Receivables/ReceivableAgeingQuery.cs) · [Owner briefing](../../backend/src/Berynx.Infrastructure/Dashboard/EfOwnerBriefing.cs) | Owner filter, branch/role matrix and populated month-end tie-out. |
| BR-M16-03 | A CSV export from the Reports workspace carries the filters and a result fingerprint. A changed result returns a conflict before exporting or writing a download audit entry. [Report handlers](../../backend/src/Berynx.Application/Reports/Queries/ReportQueryHandlers.cs) | Verify live export totals and the audit record. Scheduled exports remain open. |
| BR-M11-12 and US-M11-13 | Exact advance refund retries retain the original payout and preserve the submitted reference and request identity. [Refund persistence](../../backend/src/Berynx.Infrastructure/Receivables/EfReceivablesWriteStore.cs) · [Refund UI](../../frontend/src/app/features/receivables/m11.page.ts) | Persisted concurrent submission and refund-to-ledger tie-out on an authorized target. |
| US-M13-06 | The GST register displays recorded IRN and e-way statuses, expiry, scoped CSV and exact invoice drill-through. [Read projection](../../backend/src/Berynx.Infrastructure/Gst/EfGstDocumentRegister.cs) · [GST register](../../frontend/src/app/features/gst/gst-document-register.component.ts) | Signed-in register/CSV agreement, scope verification and real provider evidence where applicable. |

## Continued Phase Mode

This table records current dispositions for the requirements changed or rechecked in this pass. Related v2.2 stories and business rules for M01–M19 remain listed in the module matrix below. The v2.4 compatibility crosswalk and recorded decisions govern pilot scope. [Current verification and owner dependencies](PHASE-1-FINALIZATION-CHECKPOINT.md#continued-phase-mode) · [v2.4 crosswalk](BRD-V2.4-COMPATIBILITY-REVIEW.md) · [v2.4.1 approval record](../decisions.md#v241-scope-and-operating-decisions)

| Requirement | Current disposition | Evidence and outstanding acceptance |
| --- | --- | --- |
| DIF-P1-02 AC-06 · Exact approval, schedule, receipt and note destinations | Implemented but unverified on persistent data | Order 360 links to exact M02 requester status, the scoped M06 order schedule and M11 receipt or note. The note shows cancellation status and reason. Existing entitlements apply. Full dispute details remain open. [Order 360](../../frontend/src/app/features/sales-orders/order-overview.component.ts) |
| US-M11-10 · Period opening, transactions, reversals and closing | Defective in prior checkout, corrected in source | Reads tenant- and branch-bound posted M10/M11 vouchers. Separates debits and credits from pre-period balance. Refunds and reversals use their own voucher dates. Live reconciliation and authorized opening imports remain open. [Read model](../../backend/src/Berynx.Infrastructure/Receivables/EfCustomerStatements.cs) |
| US-M11-10 · Ageing and private statement delivery | Partially implemented | Current open invoice ageing is displayed separately from the selected statement period. PDF and private statement sharing/confirmation require completion of the document-access flow and applicable approval. [M11 module](../modules/P1-M11.md#customer-statement-and-linked-receivables) |
| US-M13-02 · GST exception visibility | Defective in prior checkout, corrected in source | Review notes join to the scoped posted invoice in the selected month. The exception links to the M10 source under its permissions. Named-role isolation and complete exception review workflow remain open. [GST workspace query](../../backend/src/Berynx.Infrastructure/Gst/EfGstReadStore.cs) |
| US-M13-03/04 and BR-M13-04 · Booked purchase tax, export and eligibility corrections | Partially implemented | Read and export share voucher-linked forward-charge amounts and signed reversals. The current aged-unpaid review is available. Statutory eligibility changes, reverse charge and GSTR-3B ledger reconciliation remain blocked on finance policy and source verification. [GST module](../modules/P1-M13.md#booked-purchase-tax-register-export) |
| R-A01 and US-M16-04/05 · Ageing and CSV | Partially implemented | Current ageing, branch/customer and bucket criteria, invoice drill-down and audited export are wired. Historical as-of reporting and comprehensive working capital remain open. Export uses the completed report criteria and protects spreadsheet text cells. [M16 module](../modules/P1-M16.md#current-receivable-ageing-and-audited-export) |
| M02 BRD v2.2 §7.2 · Breached-password validation | Missing | ASP.NET Identity is the credential authority. An approved breached-password source and outage behavior remain open. [Identity API](../../backend/src/Berynx.Api/Program.cs) |
| RMC-P1B-09/10 | Implemented but unverified in the owner's environment | The existing isolated direct-supply rehearsal documented independent supplier and buyer quantities. The current named-UAT multi-supplier, role, retry and correction matrix remains open. [Rehearsal](PHASE-1-FINALIZATION-CHECKPOINT.md#direct-supply-rehearsal--10-december-2026) |
| OD-RMC-01–09, NFR-RMC acceptance and named provider-off proof | Blocked where owner or accountant input is required | Commercial and tax mappings, bank verification, private share, deterministic intake rules, real provider setup and pilot acceptance are separate decisions and evidence. [Dependency package](PHASE-1-FINALIZATION-CHECKPOINT.md#owner-dependencies-for-phase-1-closure) |
| Phase 2–5 scope | Deferred by approved scope | The future-scope crosswalk below governs. |

### v2.3 acceptance criteria

| Approved order | Acceptance criterion | Current disposition |
| --- | --- | --- |
| DIF-P1-02 | AC-04 · Proven partial fulfilment and invoice eligibility | Implemented but unverified in current persistent run. Earlier isolated direct-supply rehearsal covers one partial case. |
| | AC-05 · API redacts cost for restricted users | Implemented but unverified in current persistent run. Earlier isolated direct-supply rehearsal covers one restricted role. |
| | AC-06 · Open source records, including cancelled/void | Partially implemented. Implemented sources include exact requester approval, schedule, receipt, notes and cancelled-state UI. Full dispute detail remains open. |
| DIF-P1-04 | AC-10 · Separate order and dispatch discrepancy quantities | Implemented but unverified in current persistent run. Unit and component coverage exists. |
| | AC-11 · Duplicate completion cannot double-count | Implemented but unverified in current persistent run. |
| | AC-12 · No unverified acceptance represented as proof | Implemented but unverified in current persistent run. Earlier persisted direct-supply scenario verified this gate. |
| DIF-P1-01 | AC-01 · Unknown remains unknown without complete costs | Implemented but unverified in current persistent run. |
| | AC-02 · Duplicate freight and tenant isolation | Partially implemented. Source attribution exists. Representative freight controls and full cost coverage remain open. |
| | AC-03 · Approved GST-exclusive freight change reflected | Partially implemented. Complete attribution and confirmed worked example remain open. |
| DIF-P1-03 | AC-07 · Overdue count agrees with receivables under same scope and date | Partially implemented. M16 uses the existing open-invoice source. Current persistent cross-view tie-out is pending. |
| | AC-08 · Restricted staff cannot approve through briefing | Implemented but unverified in current persistent run. |
| | AC-09 · Updates follow source transactions | Implemented but unverified in current persistent run. Earlier isolated direct-supply rehearsal covered delivery and billing state changes. |
| DIF-P1-05 | AC-13 · Manual share works without Meta token/account | Partially implemented. Quotation click-to-chat exists. Private financial documents and statements remain open. |
| | AC-14 · Audit shows Share opened | Partially implemented. Implemented for quotation. Further document flows remain open. |
| | AC-15 · Expired link denies access | Partially implemented. Quotation expiry and revocation exist. Private financial document support remains open. |
| DIF-P1-06 | AC-16 · Same resulting documents in both modes | Partially implemented. Enquiry, quotation and supplier payment use shared forms; persistent acceptance and remaining workflows remain open. |
| | AC-17 · Clear validation and accurate save state | Partially implemented. Existing tested forms provide feedback. Broader coverage is pending. |

## Current execution register · 10 December 2026

The later supplier settlement increment implements the bank/cash and gross allocation portions of BR-M07-05/07 and US-M07-06/07, including explicit withholding-rule preview, outstanding update, retained and applied advance, and a separate authorized reversal. The supported BR-M13-04 review uses the current unsettled bill balance in scope. The current supplier statement and CSV implement the verified M07 posting slice of US-M07-08. Full accounting opening import coverage, withholding policies outside the supported bases, and full statutory GST acceptance remain open. [M07 source and verification](../modules/P1-M07.md#supplier-statement-and-csv--10-december-2026) · [Settlement evidence](PHASE-1-FINALIZATION-CHECKPOINT.md#supplier-settlement-and-gst-follow-up--10-december-2026)

The module map below is historical where this register gives newer evidence. Current Phase 1 status is partial. The [screen/API map](PHASE-1-FRONTEND-BACKEND-INTEGRATION.md) provides the baseline routes and source owners. The [finalization checkpoint](PHASE-1-FINALIZATION-CHECKPOINT.md) records executed checks and prerequisites. The [approved differentiator register](../modules/P1-V2.3-DIFFERENTIATORS.md) retains all 12 stories and 17 acceptance criteria in their established execution order. The [v2.4 crosswalk](BRD-V2.4-COMPATIBILITY-REVIEW.md) covers all proposed requirements and the [controlled v2.4.1 decisions](../decisions.md#v241-scope-and-operating-decisions) gate Phase 1B. The full requirement-level Phase 1A disposition and persistent acceptance remain open.

| Requirement and disposition | Implementation and evidence | Test and remaining blocker |
| --- | --- | --- |
| M01 licence workflow and NFR-13 · Defective, fixed in code | `/setup/platform` keeps the licence, plan and module controls available when audit or first-invitation reads fail. Shows a section-specific unavailable state and reload action. A suspended or cancelled subscription cannot submit plan changes through the screen, in line with `AssignSubscriptionAsync`. Existing Platform Admin authorization and API contracts. No migration. [Setup](../../frontend/src/app/features/onboarding/setup.page.ts) · [Licence panel](../../frontend/src/app/features/onboarding/tenant-licence-panel.component.html) | Component regression for two optional reads failing, reload and suspended status. Persistent platform/tenant provisioning and access verification still pending. |
| M01 licence retry and US-M02-03 · Fixed | Licence refresh retry clears the old alert and preserves the save confirmation with a single mutation. Role clone selects the clone and retains confirmation. Role delete keeps confirmation visible even if its list reload fails. No API, migration or grant change. [Setup regression](../../frontend/src/app/features/onboarding/setup.page.spec.ts) · [Role regressions](../../frontend/src/app/features/identity-access/m02.page.spec.ts) | Focused component suites passed. Named workspace provisioning, email delivery, actual role sign-in journeys, and the BRD §7.2 breached-password check remain open. |
| BR-M07-06, US-M07-06 · Partially implemented | `/m07/procurement` → Supplier payables, `GET /api/v1/m07/payables`, EF M07/M12 source join. Licence, PO view grant and `global.view_cost` effective scopes intersect before selecting data. Open purchase bills have searchable source references, due-date and MSME filters, pagination, recorded outstanding and signed reversal exclusion. No migration or new permission seed. [Handler](../../backend/src/Berynx.Application/Procurement/Queries/ProcurementQueryHandlers.cs) · [Query](../../backend/src/Berynx.Infrastructure/Procurement/EfProcurementReadStore.cs) · [UI](../../frontend/src/app/features/procurement/supplier-payables.component.ts) | Offline scoped SQL translation, MSME boundaries, anonymous access denial and Angular visibility. Persistent payable and role tie-outs pending. Multiple-bill payment and TDS preview remain open. |
| BR-M07-05/07 and US-M07-07 · Supported settlement implemented | Matched supplier bills support verified bank or cash payments, configured withholding, multi-bill allocations, advances and separately posted reversals. The original and offsetting vouchers retain audit history. [Module record](../modules/P1-M07.md) · [Accounting decision](../decisions.md#phase-1a-supplier-settlement-interpretation) | Accountant authorization for effective real rules and mappings, policy extensions, bank evidence, refunds, and populated PostgreSQL acceptance remain open. |
| US-M07-08 and SCR-M07-07 · Procurement statement implemented | `/m07/procurement` → **Supplier statement**. `GET /api/v1/m07/supplier-statements`, `/options` and `/export.csv` join authorized M12 party lines to M07 originals and reversals. Full branch scope under the three existing grants. Current due-date ageing uses the existing allocation balances. No migration. [Read model](../../backend/src/Berynx.Infrastructure/Procurement/EfSupplierStatements.cs) · [UI](../../frontend/src/app/features/procurement/supplier-statement.component.html) | Current PostgreSQL payment/advance/reversal and export reconciliation pending. Accountant-authorized opening and manual adjustments require separate M12 reconciliation. |
| DIF-P1-02 AC-06 · Additional exact source links implemented | Order 360 opens the exact M12 voucher, M07 goods receipt and M19 dispute activity by ID. These use existing scoped source APIs. The voucher drawer links its original or reversal voucher. [Source links](../../frontend/src/app/features/sales-orders/order-overview.component.ts) | Full current-state dispute detail, other nonlinked document types and persisted acceptance are tracked under [DIF-P1-02](../modules/P1-V2.3-DIFFERENTIATORS.md#order-360-and-delivery-reconciliation). |
| DIF-P1-06 BR-06.1–06.4 · Guided supplier payment form | M07 uses the same role/user guidance preferences as M04 and M05, and the same inputs, verification and posting path in both modes. Changes to the payment reference clear verification. [Payment form evidence](../../frontend/src/app/features/procurement/supplier-payments.component.spec.ts) | Wider workflow guidance, in-app preference editing and named workspace acceptance remain open. |
| BR-M13-04, US-M13-03/04 · Partially implemented | `/m13/gst` and `/api/v1/m13/workspace` show booked eligible and ineligible forward-charge allocations from M07 line snapshots tied to a posted M12 source voucher. Reversals show signed reductions on their voucher date. M13 all/branch grants constrain results. Return net payable requires reconciliation. No migration. [Read store](../../backend/src/Berynx.Infrastructure/Gst/EfGstReadStore.cs) · [UI](../../frontend/src/app/features/gst/m13.page.ts) | Offline SQL scope and signed aggregate translation plus Angular rendering. Persistent invoice-to-ledger checks, 180-day review, export and applicable statutory credit decisions remain open. |

Updated: 2026-11-27. BRD v2.2 baseline: **172 M01–M19 user-story identifiers** and **162 M01–M19 business-rule identifiers**. The six v2.3 DIF-P1 requirements are approved scope and tracked separately below; they are not included in the v2.2 identifier counts. The matrix records current implementation disposition, not acceptance evidence; no module is marked COMPLETE without persisted golden-path/UAT verification.

| Module | BRD stories | Rules | Coverage disposition | Evidence / outstanding blocker |
|---|---|---|---|---|
| M01 Tenant & onboarding | US-M01-01..08 | BR-M01-01..05 | PARTIAL | Setup/API code exists; provisioning DB tests skipped. |
| M02 Identity, RBAC, MFA, approvals | US-M02-01..08 | BR-M02-01..05 | PARTIAL | Unit/API code exists; DB-dependent MFA/RBAC/session tests skipped. |
| M03 Masters | US-M03-01..13 | BR-M03-01..10 | PARTIAL | Master UI/API and EF model exist; tenant/branch DB acceptance not run. |
| M04 CRM & enquiries | US-M04-01..08 | BR-M04-01..06 | PARTIAL | Enquiry UI/API exist; persisted enquiry→quotation journey unverified. |
| M05 Quotations | US-M05-01..09 | BR-M05-01..07 | PARTIAL | Quotation UI/API and approval source exist; conversion E2E unverified. |
| M06 Sales orders | US-M06-01..08 | BR-M06-01..07 | PARTIAL | Route/API/entity and migration now present; credit, amendment, fulfillment and quotation conversion not DB-verified. |
| M07 Procurement | US-M07-01..11 | BR-M07-01..12 | PARTIAL | PO, GRN, matched invoices, supported payments and reversals, verified M07 statements and CSV are implemented. Current PostgreSQL reconciliation, opening imports, supplier refunds and unsupported withholding policies remain open. |
| M08 RMC/material delivery | US-M08-01..13 | BR-M08-01..16 | PARTIAL / M18 BLOCKED | Authorized no-OTP evidence review, rejection/resubmission, audit and M09/M10 persisted-fact gates implemented; secure M18 upload/scan/preview provider and several other M08 stories remain incomplete. |
| M09 Delivery challans | US-M09-01..05 | BR-M09-01..05 | PARTIAL | M08 review/resubmission synchronizes status and evidence snapshot transactionally; M10 revalidates matching trip/challan facts. Correction/worklist gaps and PostgreSQL acceptance remain open. |
| M10 Sales invoicing | US-M10-01..13 | BR-M10-01..15 | PARTIAL / M18 BLOCKED | Atomic M12-backed invoice posting and persisted M08/M09 fact revalidation implemented; live new-delivery flow awaits secure M18 evidence provider; charge, TCS, cancellation and DB tie-outs remain open. |
| M11 Receipts & collections | US-M11-01..15 | BR-M11-01..14 | PARTIAL | Cash/bank/UPI, cheque states, notes, advances and supported adjustments use existing M12 paths. The posted-source statement and ageing are wired. Persistent reconciliation, retention, bank import and private statement sharing remain open. |
| M12 Accounting | US-M12-01..10 | BR-M12-01..11 | PARTIAL | Effective-dated tenant ledger mappings, account CRUD controls and transaction-aware M10/M11 source posting are implemented; statements/reversals and DB-backed reconciliation remain unverified. |
| M13 GST | US-M13-01..08 | BR-M13-01..10 | PARTIAL | Posted-source workspace, aged purchase review, booked purchase-tax CSV and scoped exceptions implemented. Statutory eligibility, remaining register sections, portal/export validation and ledger tie-out remain open. |
| M14 Expenses & other income | US-M14-01..09 | BR-M14-01..11 | PARTIAL | Expense UI/API and schema present; approval and ledger posting not DB-verified. |
| M15 Dashboard | US-M15-01..06 | BR-M15-01..04 | PARTIAL | Query-backed UI/API exists; KPI tie-out and drill-down acceptance unverified. |
| M16 Reports | US-M16-01..07 | BR-M16-01..06 | PARTIAL | Current receivable ageing and four existing reports support audited CSV. Reconciliation across modules, remaining reports, historical ageing, and other output formats remain open. |
| M17 Promotion & catalogue | US-M17-01..08 | BR-M17-01..07 | PARTIAL | Catalogue/consent manager, API endpoints and EF tables exist; campaigns, provider templates/wallet, PDF/QR and public quote journey missing. |
| M18 Cross-cutting platform services | US-M18-01..08 | BR-M18-01..06 | PARTIAL | M18 secure document storage/scanning/access source and deployment package exist; import/undo, global search, notification preferences, tenant export, versioned templates, help/settings and full attachment coverage remain open. |
| M19 Quality samples & disputes | US-M19-01..05 | BR-M19-01..05 | PARTIAL | Tenant grade criteria, samples/tests, trip/order/site links, M18 clean report references, dispute workflow/history, M10 posted-invoice holds, role-based in-app manager notice and plant/customer counts exist. Project/site-specific criteria, lot/heat certificates, scheduler-backed reminders, dispute value/drill-down, verified replacement/M11 credit note and PostgreSQL acceptance remain open. |

## Verification boundary

- Frontend/API contracts were code-audited; only the Angular production build and unit suite are verified in this pass.
- Backend Release build and in-memory/unit tests pass as recorded in `PHASE-1-TEST-READINESS.md`.
- EF model is synchronized to the new migration, but PostgreSQL deployment and schema/constraint behavior remain unverified.
- The combined migration supersedes no existing migration and is not executed. Existing individual module SQL schemas overlap it; follow `database/scripts/PHASE-1-DEPLOYMENT-ORDER.md` before any owner-run deployment.
- The 23 persistence-dependent NUnit tests remain PENDING until an explicitly configured disposable PostgreSQL database ending in `_test` is authorized.

**Overall acceptance: PARTIAL / NOT UAT-READY.**

## Automated coverage gate

The requested 90% line-and-branch threshold remains unverified in this checkout. Historical measurements and regression commands are recorded in the [test-readiness checkpoint](PHASE-1-TEST-READINESS.md). The current acceptance register tracks tenant scope, financial persistence, posting and cross-module checks separately.
## Approved v2.3 differentiator traceability (implementation status tracked separately)

The v2.2 module counts and statuses above remain the baseline. The product owner approved all six additive DIF-P1 requirements on 2026-11-26; their local story labels are disambiguated below by DIF ID. Approval is not implementation, test, database-validation or UAT evidence. Phase 2-5 differentiators remain planning-only.

| Addendum requirement | Priority | Proposed stories / acceptance criteria | Existing v2.2 traceability | New behavior to verify (without duplicating baseline) | Status |
|---|---|---|---|---|---|
| DIF-P1-01 Profit Leakage Control | P0 | US-01..02; AC-01..03; BR-01.1..1.5 | M03, M05-M08, M10, M12, M15-M16 | Explain expected/committed/estimated/realized contribution from existing approved costs and posted billing; unknown is not zero; source costs counted once; advisory variance alerts. | APPROVED / IMPLEMENTATION NOT VERIFIED |
| DIF-P1-02 One-Click Order 360 | P0 | US-03..04; AC-04..06; BR-02.1..2.5 | M04-M12, M15-M16, M18 | Read-only order projection with real document links, computed statuses, scope-aware redaction, and Not started state for absent documents. | APPROVED / IMPLEMENTATION NOT VERIFIED |
| DIF-P1-03 Owner Daily Briefing | P0 | US-05..06; AC-07..09; BR-03.1..3.5 | M02, M06-M08, M10-M12, M15-M16, M18 | Shared KPI sources, explicit branch/time boundaries, source drill-down, permission-aware actions and separate zero/unknown/pending states; no AI requirement. | APPROVED / IMPLEMENTATION NOT VERIFIED |
| DIF-P1-04 Dispute-Proof Delivery Reconciliation | P0 | US-07..08; AC-10..12; BR-04.1..4.6 | M06-M11, M19 | Reconcile planned/dispatched/accepted/rejected/returned/challaned/invoiced quantities with UOM, verified evidence and duplicate-event protection; keep exceptions visible. | APPROVED / IMPLEMENTATION NOT VERIFIED |
| DIF-P1-05 WhatsApp Manual Share / Link-First | P1 | US-09..10; AC-13..15; BR-05.1..5.5 | M05, M09-M11, M17-M18 | User-launched wa.me text + secure expiring/revocable document link; audit Share opened only. No provider token, automatic send, scheduled marketing, or delivery claim. | APPROVED / IMPLEMENTATION NOT VERIFIED |
| DIF-P1-06 Guided Simple Mode | P1 | US-11..12; AC-16..17; BR-06.1..6.4 | M01, M03-M11, M18 | Role-aware guided UI over the same forms/API/rules, preserves progress and accessibility, and cannot bypass validations or approvals. | APPROVED / IMPLEMENTATION NOT VERIFIED |

## v2.3 future-scope crosswalk (not Phase 1 acceptance)

Original E2/E3/E4/E5 epic meanings and IDs remain those in BRD v2.2. The roadmap is approved for planning only; no Phase 2-5 implementation is authorized by this approval.

| Phase | Addendum IDs | Existing epic links | Additive requirement focus | Status |
|---|---|---|---|---|
| 2 | DIF-P2-01 | E2-01 Inventory and stores | Reconcile GRN, stock movements, site issues, consumption and counts; explain leakage. | FUTURE / NOT IMPLEMENTED |
| 2 | DIF-P2-02 | E2-02 Procurement depth | Explainable supplier reliability from on-time, accepted quantity, quality outcomes and price variance. | FUTURE / NOT IMPLEMENTED |
| 2 | DIF-P2-03 | E2-03 Commercial controls | Simulate customer rate changes and margin impact from approved cost/price data. | FUTURE / NOT IMPLEMENTED |
| 2 | DIF-P2-04 | E2-04 Financial control; E2-05 Management analytics | Rule-based collections risk worklist; probability only after governance. | FUTURE / NOT IMPLEMENTED |
| 2 | DIF-P2-05 | E2-09 Subscription billing | Module plans, usage and safe self-service plan changes; no entitlement bypass. | FUTURE / NOT IMPLEMENTED |
| 2 | DIF-P2-06 | E2-10 Languages and localization | Hindi/Marathi/Gujarati guided workflow labels and validation messages; preserve currency/document records. | FUTURE / NOT IMPLEMENTED |
| 2 | No new DIF ID | E2-06 GSTR-2B; E2-07 Fixed assets; E2-08 TDS reconciliation | Existing v2.2 scope is retained unchanged. | BASELINE FUTURE SCOPE |
| 3 | DIF-P3-01 | E3-01 Projects and sites | Project 360 over existing transaction/project references. | FUTURE / NOT IMPLEMENTED |
| 3 | DIF-P3-02 | E3-02 Estimation/BOQ; E3-03 WBS/schedule/budget | Budget vs actual vs committed by cost code, approved baseline, forecast and variance reasons. | FUTURE / NOT IMPLEMENTED |
| 3 | DIF-P3-03 | E3-04 Site execution | Site daily pulse with progress, materials, workforce, blockers and evidence. | FUTURE / NOT IMPLEMENTED |
| 3 | DIF-P3-04 | E3-05 Contractors/work orders; E3-06 Measurement/RA billing | Contractor certification, retention, measurement evidence, pending RA bills and cost-to-complete. | FUTURE / NOT IMPLEMENTED |
| 3 | DIF-P3-05 | E3-07 Variations | Pre-approval cost, time, work-package and downstream billing impact. | FUTURE / NOT IMPLEMENTED |
| 4 | DIF-P4-01 | E4-01 Drawings; E4-02 RFI/submittals | Permission-aware decision and evidence chain. | FUTURE / NOT IMPLEMENTED |
| 4 | DIF-P4-02 | E4-03 Issues; E4-04 Quality | Exception cockpit links NCR, delivery disputes, lot/test evidence and closure without duplicate incidents. | FUTURE / NOT IMPLEMENTED |
| 4 | DIF-P4-03 | E4-05 Safety; E4-06 Equipment | Sourced cost/schedule impacts for incidents, downtime and equipment availability. | FUTURE / NOT IMPLEMENTED |
| 4 | DIF-P4-04 | E4-07 Punch list/closeout | Handover completeness across snags, as-builts, approvals, warranties and evidence. | FUTURE / NOT IMPLEMENTED |
| 5 | DIF-P5-01, DIF-P5-02 | E5-05 Analytics and AI | Authorized, read-only cited assistant; governed, explainable forecasting with uncertainty and opt-out. | FUTURE / NOT IMPLEMENTED |
| 5 | DIF-P5-03 | E5-01 Batching; E5-02 Fleet/GPS | ETA, plant actual-vs-plan and quality deviations grounded in source evidence. | FUTURE / NOT IMPLEMENTED |
| 5 | DIF-P5-04 | E5-03 Integrations | Optional official WhatsApp Cloud API and existing GST/payment integrations; tenant opt-in, consent, provider and quota safeguards. | FUTURE / NOT IMPLEMENTED |
| 5 | DIF-P5-05 | E5-04 Full offline field operations | Idempotent sync, conflict resolution, device security and explicit sync state. | FUTURE / NOT IMPLEMENTED |

**Coverage boundary:** The DIF-P1 approval is a product scope decision only. This crosswalk is requirements traceability only. It does not assert source-code coverage, test coverage, UAT or release approval. The v2.3 Phase 2–5 additions are outcome-level enhancements, not replacement epic specifications or complete new acceptance-criterion sets; v2.2 epic stories and gates remain authoritative, and further decomposition requires product-owner approval. Map each approved DIF ID to executable acceptance tests during implementation; retain v2.2 phase gates and additive migration rules.

## Workflow implementation status refresh — 2026-11-26

The rows above reflect code status, not approval or release readiness. The authorized no-OTP supervisor review and persisted M09/M10 verification gates now exist in source. The workflow remains **blocked on the M18 secure attachment provider**: verification refuses to proceed without tenant-bound, clean-scan evidence and a short-lived preview link; no arbitrary URL/file reference is accepted. See `docs/modules/P1-M08.md` through `P1-M12.md` for implementation boundaries, SQL paths, checks, and remaining requirements. Database-backed tests remain pending; UAT is not claimed.
