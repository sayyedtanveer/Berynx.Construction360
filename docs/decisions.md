# Decisions and Open Validations

## Phase 1 small-business foundation

The product owner authorized enhancements to the existing Phase 1 foundation. The same authorized Company Admin can carry out ordinary operations within the company’s current licence, permission and branch scope. Design and acceptance retain mandatory independent approvals, statutory controls, posted records and tenant boundaries. The requirements also apply to future modules under the normal phase authorization process.

| Area | Implementation direction | Decision or verification required |
| --- | --- | --- |
| Contextual master creation | Reuse the M03 drawer and standard creation commands. Keep the transaction form open and select the new row where the transaction allows it. | Verify the new master and resulting transaction through the signed-in application and PostgreSQL with both permitted and restricted roles. |
| Workbook setup and updates | Extend M03 import validation, preview, batch history and audited writes, and surface the workflows through M18. Export only authorized fields. Treat a bulk edit as an explicit update of an existing versioned record and retain its identity and references. | Confirm any identity, permission, banking or financial workbook handling against its dedicated workflow. Use the existing M01/M12 opening balance process. |
| Numbering | Extend the existing M01 numbering infrastructure with safe defaults. Keep external references distinct. Apply changes prospectively and preserve issued references. | Verify each participating series against its approved scope and lifecycle. Obtain the applicable accountant approval for statutory series changes. |
| Approval policies | Reuse the M02 engine. An optional action may run directly where its approved policy allows it. Mandatory review, independent approvers, historical decisions and pending snapshots retain their existing protections. | Classify each eligible action before enabling policy changes for it. Guided Simple Mode remains a presentation preference. |
| Company onboarding | Retain the M01 setup aggregate, authorized opening workflow and optional staff invitations. Guide users through only the steps applicable to their business. | Verify single-admin standard trading and approved RMC journeys with actual authorized persisted records. |

Proposed decisions do not equal customer approval. Amend this log during implementation.

| ID | Topic | Proposal | Status |
|---|---|---|---|
| ADR-001 | Repository | One root Git repo; separate `backend/` and `frontend/` projects | Proposed |
| ADR-002 | Backend | .NET 10 LTS if SDK/dependencies support it | Proposed |
| ADR-003 | Angular | Select compatible current version after checking environment | Proposed |
| ADR-004 | Scope | Gate 0 scaffold only, then Phase 1 modules in BRD order | Proposed |
| ADR-005 | DB | PostgreSQL + EF Core migrations owned by backend; manual SQL deployment from P1-M02 onward | Superseded for deployment by ADR-009 |
| ADR-006 | Backend target | .NET 10 LTS (`net10.0`) | Selected; .NET 10.0.404 restore/build and NUnit unit tests verified for P1-M02 |
| ADR-007 | Frontend | Angular 22.3.0 + Vitest on Node 24.19.0 | Selected |
| ADR-008 | Tenant identity | Resolve tenant only from a validated JWT `tenant_id` claim | Enforced; locally issued JWTs are accepted only after active membership/session validation |
| ADR-009 | Schema deployment | Keep EF Core migrations as schema source; deploy reviewed PostgreSQL scripts manually, never migrate at startup | Required for P1-M02 onward |
| ADR-010 | M01/M02 authentication ownership | ASP.NET Core Identity is the sole local credential and token authority; one account per normalized email, tenant-scoped memberships, provider retained only for email delivery; no mobile/SMS OTP | Approved by product owner; implementation and database verification in progress |
| ADR-011 | PlatformAdmin bootstrap | Mint the global PlatformAdmin claim only for Identity IDs explicitly listed in server configuration; no tenant-facing role-grant API | Selected for SaaS foundation; operator-managed bootstrap |
| ADR-012 | v2.3 differentiator scope | Approve DIF-P1-01..06 for Phase 1 implementation in the documented order; approve DIF-P2..P5 for planning only | Product owner approved 2026-11-26; implementation and release evidence tracked separately |
| ADR-013 | M08 receiver verification | No OTP/SMS in Phase 1; completed trips with receiver evidence require an authorized Dispatcher/Supervisor review, persisted reviewer/time/reason, and fail-closed M18 asset validation | Product owner decided 2026-11-27; source workflow implemented, secure M18 provider and database verification pending |

## Gate 0 technical notes

- These are the original Gate 0 environment findings. Current SDK/build and
  module verification status is recorded in ADR-006 and
  [P1-M02](modules/P1-M02.md).
- The backend targets .NET 10 as requested. This machine has only .NET SDK
  8.0.200, so restore, build, and test verification remain blocked until the
  .NET 10 SDK is installed. The target was not silently downgraded.
- Angular CLI 22.3.0 is pinned in the workspace. Node 24.19.0 satisfies its
  published Node engine range; the globally installed Angular CLI 19.2.14 was
  not used to scaffold the workspace.
- PostgreSQL 16 and 17 services were found running with port 5432 listening.
  No database credentials were supplied, so the app connection was not tested
  and no schema or migration was created.
- JWT validation is configured to fail closed. There is no token issuer,
  login/session API, tenant onboarding, or tenant-owned business entity in
  Gate 0. Tenant resolution reads only the authenticated principal's
  `tenant_id` claim; no request header, query, or route value selects a tenant.
- Authorization middleware uses authenticated principals and a role-claim
  mapping; tenant roles and permission policies belong to P1-M02. Immutable
  business-audit persistence and multi-step financial posting transactions
  were not added without their module contracts or data model. EF Core
  `SaveChanges` provides the persistence boundary; explicit posting
  transactions will be introduced with the first applicable module.

## Business/legal validations still open
- GST, e-invoice, e-way bill, TDS/TCS and MSME rules: verify current applicability and get CA/owner approval.
  - M10 TCS (Sec. 206C(1H)): `M10TcsEnabled`, `M10TcsAnnualThreshold`, and `M10TcsRatePercent` are tenant-configurable and off by default; CA/owner must confirm turnover applicability, threshold, and rate per pilot tenant.
  - M10 IRN portal cancellation window: `M10EInvoiceCancellationWindowHours` defaults to 24 hours; CA/owner must confirm portal policy.
  - M11 Credit/Debit notes: statutory GST credit-note time limit (Sec. 34 CGST Act) and approval thresholds require CA/owner confirmation.
- Phase 1 GRN and Phase 2 inventory valuation cutover: approve migration and reconciliation plan.
- Subscription billing provider and timing; tenant pricing/commercial policy.
- Cloud region, RPO/RTO, retention and operational approvals.
- Pilot-specific credit/approval thresholds, RMC pricing and invoicing variants.

## Decision template
### ADR-XXX: [title]
- Date / module / story IDs:
- Problem and alternatives:
- Decision and rationale:
- Status: Proposed / Approved / Superseded
- DB/API/UI/testing impact:
- Approver:

## 2026-11-24 · P1-M01 implementation decisions

| Decision | Rationale |
|---|---|
| Store tightly coupled setup fields in one tenant-owned JSONB aggregate with a concurrency token. Keep opening money and posting allocations relational. | A step update and go-live share one consistency boundary. Bill-wise items have stable identities after lock. |
| Provision a local ASP.NET Core Identity account linked to the tenant-scoped first-admin membership; send a protected, expiring activation link through the configured HTTPS email-delivery service. Tenant and permission checks use locally issued signed claims and active local role assignments. | Keeps authentication in one system while retaining the existing provider solely for outbound email. |
| Reserve a user seat and a message allowance when an invite is queued. Display delivered messages separately. | Pending invitations cannot oversubscribe the plan. |
| Use administrator-supplied plan limits and tax defaults. Offer neutral fiscal-year and sequence tokens for initial series, editable per branch. | Commercial terms, registration details and tax rates remain configurable. |
| Master imports stage named references for later master adoption. Number assignment requires the posting caller’s database transaction. | M01 can prepare downstream data without exposing posting or voucher operations. |
| Retain cancelled data beyond the 30-day export window pending authorized disposition. | The BRD does not supply an approved physical purge schedule or legal-hold clearance. |

## 2026-11-24 · P1-M02 implementation decisions

| Decision | Rationale |
|---|---|
| **Superseded by ADR-010.** Authentication, password hashing, JWT issuance, refresh rotation/revocation, password reset, TOTP, recovery codes, lockout and session checks are owned by ASP.NET Core Identity plus local application services. The existing provider adapter is restricted to invitation/password-reset email delivery. SMS/mobile OTP is excluded. | Product owner approved the unified local authentication model. External provider login/token capabilities are no longer required; actual email delivery remains configuration-dependent. |
| Use one Identity account per normalized email with many tenant memberships linked to the existing tenant user and role records. Login selects the only active authorized tenant automatically or returns a protected tenant-selection challenge when several are available. | Avoid duplicate credentials while preserving tenant-scoped ownership and permissions. Client-supplied tenant IDs are accepted only after server-side membership validation. |
| Use tenant-owned role assignments with permission unions across assigned roles. Data scope is the union of `All`, `Branch`, `Plant` and `Own` grants for the requested permission; role permissions do not inherit from other roles. | This is an explicit, testable evaluation rule; it avoids a hidden role hierarchy. Tenant Admin remains the immutable system role key and is subject to database last-admin protection. |
| An approval rule's configured predicates are combined with AND. If exactly one enabled rule matches, that workflow is created; no match means no approval, and overlapping rules fail closed for administrator correction. A changed pending source snapshot cancels the old request with an immutable decision and submits a new version; approved history is retained. | The BRD specifies configurable thresholds and multiple levels but does not define OR groups or conflict resolution. Silently choosing an overlapping rule would be unsafe. |
| Keep future-module approval calls behind `IM02ApprovalEngine`; M02 stores generic source type/ID and an immutable request snapshot without implementing business modules. | Reusable integration point without pre-creating M03 or later modules. |
| Generate PostgreSQL deployment scripts from the EF migration history and execute them manually. Application startup never migrates or creates schema. | Explicit deployment safety requirement; preserves EF Core as the ORM and migration source of truth. |

## Approved authentication decision details

- Passwords use the ASP.NET Core Identity password hasher and configured lockout. JWT access tokens are tenant-scoped and short-lived. Refresh secrets are stored as hashes, rotated transactionally, and revoked on reuse, logout, password reset or session revocation.
- Password reset and invitation activation links use ASP.NET Core Data Protection. Production must configure a durable, shared, access-controlled key ring. The email provider receives messages only; it must never mint access tokens or authenticate a user.
- TOTP MFA and Identity recovery codes are local. Mobile/SMS OTP is explicitly excluded from P1-M02.
- PlatformAdmin entitlement is granted only by `PlatformAdmin:IdentityUserIds` server configuration. The account must still authenticate through an active tenant membership; there is no public or tenant-admin role-grant endpoint. Configure the allowlist after securely provisioning the Identity account, then reauthenticate to receive the claim.

## 2026-11-24 · P1-M03 implementation decisions

| Decision | Rationale |
|---|---|
| Represent customers, suppliers, transporters and other trading entities as one tenant-scoped party with role records. Keep sites, contacts, supplier plants and protected party bank accounts in separate relational records. | Supports multi-role counterparties and controlled duplicate merge without duplicating legal identity. |
| Reuse the M01 onboarding JSON aggregate for tenant bank/cash accounts; retain supplier bank account numbers under tenant-scoped Data Protection and return masked values only. | Preserves the existing source of truth while protecting sensitive counterparty banking fields. |
| Keep tax and RMC rate records effective-dated and fail closed when an applicable approved rate is missing. Do not compute or rewrite posted-document snapshots in M03. | M03 owns reusable configuration; transaction modules must capture immutable rate/tax snapshots at posting. |
| Treat `CreditLimit = 0` as a zero credit cap, not as an unlimited credit account. HardBlock and SoftBlock apply their configured block/approval behavior; Warn surfaces a warning. Credit facts are usable only when invoice outstanding, confirmed-undelivered order value, unallocated advances and overdue facts are all explicitly supplied. | The BRD defines a credit limit and exposure formula but does not define zero as unlimited. Fail closed rather than silently granting unlimited credit. A tenant wanting open credit must configure a positive limit. |
| Return explicit pending/null values for transaction-derived Customer 360 metrics and define M04+ consumer contracts for transaction facts and immutable tax snapshots. | Avoids fabricating balances or implementing later transaction features prematurely. Create-in-context drawers are implemented as reusable M03 components; M04 wires them into quotation/order workflows. |

## 2026-11-25 · SaaS licensing foundation decisions

| Decision | Rationale |
|---|---|
| Snapshot plan version, quotas, price/currency, grace terms and selected modules on each tenant subscription. Plan edits do not silently rewrite existing tenant terms; an authorized reassignment creates an audited change. | Preserves commercial history and gives Phase 2 billing a stable integration contract without implementing payment processing. |
| M01 and M02 are required core modules; M03 is the currently available optional add-on. The catalogue contains only implemented modules, and later modules must be added when their routes/contracts exist. | Prevents licensing nonexistent features or creating unused navigation/API surface. |
| Meter tenant API requests atomically by UTC calendar month. At quota, tenant API calls receive HTTP 429 with an upgrade contact message; usage visibility and permitted suspended read/export access remain available. | Enforces concurrency-safe usage without blocking recovery/export paths. |
| A plan change on an existing subscription takes effect immediately; future scheduled plan changes are rejected until the model supports multiple effective subscription terms. | Avoids replacing an active entitlement snapshot before a scheduled effective date. |
| First PlatformAdmin assignment remains operator-controlled through `PlatformAdmin:IdentityUserIds`; tenant creation and employee invitation never grant this role. | Prevents self-escalation and keeps initial global privilege outside tenant-controlled APIs. |

## P1-M06 implementation decisions (proposed; owner review required)

| Decision | Rationale / open validation |
|---|---|
| Reuse the existing tenant/year/document-code number counter for `SO-YYYY-NNNNNN`, allocated inside the sales-order transaction. | Avoids a new numbering table while preserving transaction-safe order numbers. Confirm calendar-year numbering is acceptable for the tenant's fiscal-year policy. |
| For partial quotation call-offs, allocate each remaining lump charge and tax component in proportion to selected gross line value over remaining gross line value; the final call-off receives the residual. | Prevents charging the full quotation lump charge on every order. Product owner must validate this against transport, pumping, part-load and other per-delivery charge semantics before production. |
| Register M06 as an optional non-core module but do not add it to plans or existing tenant entitlements in the seed package. | Avoids silently granting access; PlatformAdmin must explicitly preserve current add-ons and assign M06 for a test tenant. |
| Keep delivered, invoiced and paid summary values unavailable until their source modules provide persisted facts. | Avoids presenting default zeros or simulated downstream success as business transactions. |

## M17 public catalogue throttling

The public catalogue endpoint is IP-rate-limited to 20 requests per minute, reusing the existing M02 authentication limit as a conservative initial technical safeguard. This satisfies the BRD requirement that public catalogue access be rate-limited without inventing a tenant message quota. Revisit the public-read threshold with pilot traffic and abuse telemetry. Public quote-request submission, CAPTCHA, and promotional provider delivery remain unimplemented; the public catalogue is not an end-to-end campaign flow.

## 2026-11-26 - Product-owner approval - v2.3 differentiator scope

The product owner approved DIF-P1-01 Profit Leakage Control, DIF-P1-02 One-Click Order 360, DIF-P1-03 Owner Daily Briefing, DIF-P1-04 Dispute-Proof Delivery Reconciliation, DIF-P1-05 WhatsApp Manual Share / Link-First, and DIF-P1-06 Guided Simple Mode for Phase 1 implementation. Implement in the exact order recorded in docs/implementation-plan.md, after closing BRD v2.2 blockers. This is scope approval only, not evidence that any differentiator is implemented, tested, database-validated, pilot-accepted, or release-ready. DIF-P2 through DIF-P5 are approved for planning only and must not be implemented in this assignment.

## ADR-014 — M19 acceptance criteria and linked financial outcomes

M19 evaluates results only against tenant-configured, effective-dated grade criteria; when a criterion is absent or ambiguous, the result remains `ReviewRequired` rather than applying a universal hard-coded threshold. Result corrections and dispute transitions remain append-only audited events. A failed 28-day test may hold linked posted invoices and notify users with the dispute-resolution permission through the existing in-app M02 notification record. M19 must not fabricate credit-note or replacement completion: those resolutions remain blocked until M11 posting or a real replacement-delivery reference is available. This is implemented partially; project/site-specific criteria, heat/lot evidence, scheduling, report value and database acceptance remain open in `docs/modules/P1-M19.md`.
## 2026-12-08 — Customer 360 transaction visibility and measures

Customer 360 shows up to the latest 100 linked records per authorized source. Whole-customer metrics require tenant-wide read access to their source modules so a partial branch or plant balance cannot be mistaken for complete exposure. Fiscal-year sales use posted invoice taxable amounts and the tenant fiscal-year start. Net collections use posted receipt amounts after refunds. Credit exposure reuses the receivables open-invoice calculation and pending order values. Profit stays unavailable until cost of sales can be attributed to the customer. Linked documents currently comprise authorized delivery evidence.

## December 8 approved write-off accounting

A receipt write-off targets a specific open customer invoice in its branch. The existing one-write-off-per-receipt representation is retained. The CA selects no GST adjustment explicitly through the effective M12 bad-debt mapping. The M02 approval snapshot binds the receipt version, invoice balance, amount, reason and treatment. M12 posts a separate journal, and the receivables read models count only adjustments linked to a posted voucher. Historical unlinked amounts require financial review.

## 2026-12-09 — Phase 1 Crystal Glass presentation

Frontend presentation uses Inter, Carbon & Copper material tokens and shared form, table, navigation and dialog patterns. Platform catalogue responses remain authoritative for availability, naming, order and eligibility. The frontend catalogue maps the existing module codes to routes, icons and category labels. The toolbar displays the company and role scope supplied by the existing context contract. Transaction drawers use the browser's modal behaviour where their form context supports it. The shell shows public quotation links independently from authenticated navigation. These choices affect presentation and keyboard interaction and require no schema or business-rule changes. Browser review and open UAT are recorded in [the Phase 1 screen register](audits/PHASE-1-CRYSTAL-GLASS-UI.md).

On 10 December 2026 the signed-in workspace adopted a plain ivory and champagne glass finish. The shell paints the desktop and mobile canvas with a CSS gradient and inset edge light. Shared surfaces use the same material tokens, with opaque treatments for controls, tables and drawers. The workspace uses no backdrop filter. Existing semantic status colors, focus outlines, reduced-motion behavior and Carbon & Copper palette remain authoritative.

## 2026-12-09 — Order 360 and delivery reconciliation pilot scope

Read models use existing document and order-line relationships and current entitlement, row access and cost permissions. Tenant identifiers in operator configuration enable the two pilots independently and default to an empty allowlist. Reconciliation uses stored order line units and the load recorded at dispatch and arrival. M10's query for verified unreserved challans is shared for invoice eligibility. The overview separates restricted or incomplete quantities from zero and exposes only securely scoped delivery proof. Neither pilot requires migration or SQL. Scope, acceptance and prerequisite evidence are tracked in [the v2.3 differentiator checkpoint](modules/P1-V2.3-DIFFERENTIATORS.md).

## 2026-12-09 — Supplier invoice matching and attributable cost

Match each supplier line to a posted GRN line for the same PO, supplier and branch. Automatic matching permits only the remaining accepted quantity after shortage and damage. Any PO price difference or cumulative invoicing above the ordered line quantity needs M02 review by an independently scoped controller. The seeded variance rule routes all positive invoice totals with an identified variance for review and sets a configurable 24-hour SLA. Use M12's purchase voucher number internally and preserve the supplier's document number separately. Keep effective ledger mappings and tax rates tenant-configured. Capture taxable-line amounts and document tax components separately.

The last eligible posted purchase rate in the same branch, product and unit supplies the quotation or direct-order material estimate. Quotation-derived orders preserve the quote's frozen rate. Dispatch scales this estimate by loaded quantity. Posted supplier invoices and identifiable posted trip expenses are independent sources. Trip expenses with an unresolved vendor/document number or a potential matching M07 supplier bill require reconciliation before inclusion. Present incomplete direct cost coverage as unknown and keep the confirmation and posting workflows available. The owner briefing uses whole-branch coverage and the India business date. Role defaults for Guided Simple Mode are configured by tenant and role key. Browser preferences follow the authenticated account.

## v2.4.1 scope and operating decisions

**Scope approval recorded.** The owner approved continuing implementation and end-to-end testing. For the direct-supply implementation, keep an explicit supplier commitment on the load, an authorized direct-site acknowledgement linked to the supplier document, and independent verified buyer evidence. Preserve the ordinary registered-vehicle path. Real commercial terms, tax configuration, live cutover and the owner's final personal UAT still require their respective evidence and sign-off.

This record applies the [10 December compatibility review](audits/BRD-V2.4-COMPATIBILITY-REVIEW.md) to the [proposed v2.4 addendum](requirements/Berynx_Construction360_BRD_v2.4_RMC_Pilot_Addendum.docx). The original v2.4 source and its requirement IDs govern references. The 5 Existing, 17 Extend, 5 New and 3 Conflict classifications and the RMC acceptance IDs remain traceable in the review. The table identifies the operating inputs and acceptance signatures each decision needs. The original AI v0.1 and its AC-01–06 remain a source dependency for separately verifying the imported requirements.

| Decision | Recommended correction and required input | Approval and acceptance |
| --- | --- | --- |
| OD-RMC-01 | Confirm principal purchase and resale for the pilot using representative buyer/supplier documents. Name the invoice parties, ship-to location, owner of goods at transfer, title/risk event and authorized receiver. Validate the commercial role and any agent-only transactions independently. | Product owner, trader and accountant. Signed transaction/document map for the golden path. |
| OD-RMC-02 | Keep buyer agreement, plant offer, PO approval, capacity and dispatch release independent. Confirm rates, validity, grade/unit, charges, allocation tolerance, part-load terms, expiry, late cancellation, replacement and required reapproval. | Trader/procurement and finance. Confirm tender and charge examples and split/alternate-plant acceptance, AC-RMC-05/06/08. |
| OD-RMC-03 | RMC-P1B-09 requires an approved third-party carrier type, evidence and scoped override path beside the registered mixer/driver flow. RMC-P1B-10 requires independent supplier delivery references and authenticated buyer evidence. Select a typed direct-site receipt equivalent with evidence, PO/line/remaining balance, explicit rejects, matching/dedup and correction rules. Approve the allowable consolidation scope. Maintain the current verified buyer predicate and resolve the older BR-M10-01 unverified approval wording against DIF-P1-04. A site acknowledgement can support only its authorized use. | Product owner, operations and accountant. Agreed evidence types, authority, role and sample documents. AC-RMC-06–09 must prove zero stock movements and independent payables/billing quantities. |
| OD-RMC-04 | Confirm credit, advances, PO and receipt approval, payment priority, branch access, delegation and segregation. Route exceptions through M02, keep finance grants separate from the platform operator and document who approves refunds and reversals. | Trader, accountant and tenant admin. Signed scope/authority matrix and scenarios for restricted roles, AC-RMC-01/10/11/17. |
| OD-RMC-05 | RMC-P1B-18 needs an authorized pilot bank-verification step before the relevant posting/allocation reduces receivables. Keep ordinary M11 post/reconcile rules. Confirm verified bank identifiers, cash/cheque evidence, duplicate scope, settlement and initial-balance rules, GST/ITC/TDS classifications, bases and mappings, complete order costs, signed cash attribution and advance policy. A screenshot can be attached as evidence pending independent confirmation. | Accountant and owner. Approve a sample payable and receivable with TDS and reversals, GST registers, cash allocation and closed-period proof. AC-RMC-10–12. |
| OD-RMC-06 | Approve pilot role grants, privacy and message-source retention, bank field masking, secure link lifetime/revocation, recipient consent and audit. Reuse v2.3 click-to-chat with “Share opened” provenance. Approve any private challan/invoice/statement share against actual M18 scope. | Tenant admin, security and product owner. Sample access matrix, consent/revocation and suppressed reminder tests, AC-RMC-02/13/17. |
| OD-RMC-07 | Approve minimal deterministic intake patterns and human confirmation, manual fallback, internal fixed-rule tasks and bounded retry/disable. Use provider-off with zero external budgets. Specify what v2.2 NFR-16 and channel-specific notifications require for Phase 1A and document any explicit pilot exception under approved manual sharing. Paid providers and actual usage settlement require their own opt-in approval. | Product owner, engineering and release owner. Named rule list, manual fallback and fake adapter approval/denial tests, AC-RMC-03/04/15/16. |
| OD-RMC-08 | Agree volumes, measurable turnaround and error targets, host/storage costs, support ownership, data retention and recovery objectives. v2.2 production targets retain their approval status. Record any different pilot numbers as explicitly approved pilot gates. | Trader, QA, engineering and release owner. Isolated three-part database/document/key restore and load evidence, AC-RMC-18/19. |
| OD-RMC-09 | Approve exact RMC-P1B IDs, corrected criteria and defer register after confirming Phase 1A exit. Record the applicable v2.3 product decisions without reopening the six approved differentiators. Keep product scope, technical readiness, trader acceptance and production release separate. | Product owner, accountant, engineering/QA and release approver. Signed Phase 1B scope, representative AC-RMC-20 and separate cutover authorization. |

**Phase 1A configuration still needed.** For approved M07 supplier settlement, the accountant must supply effective-dated TDS categories, threshold and taxable-basis evidence, cash/bank and supplier advance and TDS payable mappings, and representative allocations including reversals. The existing M03 supplier category and M07 payment entities alone cannot determine this policy. The booked purchase-tax register shows signed source evidence, while M13 statutory credit, ageing/reversal review and full GSTR-3B reconciliation have their own approval and testing gates.

**Current read model conventions.** M07 open bills use the due date for overdue and India business date for display. BR-M07-06 bands use recorded invoice age above 30 days, at 40 days and at 45 days. This is a worklist signal. The accounting treatment of statutory deadlines follows the approved contract/policy. M13 books the evidence from a matched invoice or its linked reversal in the corresponding voucher period. This does not certify return eligibility or change posting behavior.

## Phase 1A supplier settlement interpretation

### Supplier offer selection into purchase orders

The existing PO line retains the agreed or authorized overridden base-unit rate. The recorded offer discount reduces its taxable amount. Known freight and other offer charges are copied once per selection. The recorded quoted tax above the independently resolved material GST is retained on the PO as a separately labeled aggregate quote amount. The API rejects negative residuals and residuals above the recorded charge base. This commercial value carries no statutory rate allocation and does not set invoice tax, recovery or ledger treatment. Recoverable tax remains comparison evidence and is excluded from the PO payable calculation. Cost-scoped PO detail exposes the captured commercial evidence independently of later offer changes.

BR-M07-05/07, US-M07-07 and v2.2 §10.2 govern settlement. The supplier payable is debited for gross and separate credit lines record the amount paid and applicable withholding. Bill allocations apply to gross payable. A balance retained as an advance stays on the supplier’s party payable account, with a distinct unallocated amount in M07. Application to a bill requires the same party, branch and payable ledger. This preserves financing records without introducing a second ledger. Payment-level withholding is stored with the frozen rule, and is not apportioned to particular bills without an approved attribution policy.

Record only verified external payments. The posting actor confirms the existing bank or cash reference after reviewing the effective policy, and the API compares the expected net against its calculated amount. Same-submission replay is idempotent. Reference uniqueness is scoped to branch and funding mode for active posted records. A reversal records the reason, mirrors the original voucher and removes its active effect on all allocated bills while preserving allocation rows. Applying a supplier advance is an audited subledger action in an unlocked period. It does not create a second bank or cash movement.

Production rules must be accountant-authorized for the actual supplier category and date. The pilot fixture uses a synthetic category, invented threshold/rate and separate test ledger names solely to assert existing BRD arithmetic. The supported rule forms explicitly identify exemption or an approved rate on gross above a per-payment threshold. Annual/aggregate thresholds, a different taxable basis, bank charges, RCM and supplier credit/refund posting require independently confirmed workflows. No rule from this implementation completes an open v2.4.1 decision.

### Supplier statement read model

US-M07-08 uses M12 posted payable party lines linked to their verified M07 bill or payment. Opening is the signed balance before the selected start date. Each original and offset enters on its own voucher date. Current bill ageing uses the existing M07 allocations and the bill due date. The report requires overlapping whole-branch grants for purchase view, supplier payment view and cost. Gross payments and advances can span individual purchase owners. The CSV applies that same read scope. The report covers verified procurement postings. Accountant-approved opening imports and manual adjustments are reconciled separately in M12.

### Customer statement and statutory source extracts

US-M11-10 uses the posted party lines of verified M10 and M11 source vouchers. The period includes original, reversal, refund and write-off movements on their own voucher dates. Opening covers verified activity before the period. The current due-date ageing in M11 and R-A01 uses the existing invoice-balance source, with unallocated advances affecting the statement balance independently. Historical ageing and imported or manual opening transactions require separate reconciliation evidence.

US-M13-04 exports booked forward-charge tax in the visible and export-authorized period and branches. Signed purchase reversals use their posting date. The extract keeps statutory return readiness and reconciliation as separate acceptance gates.
