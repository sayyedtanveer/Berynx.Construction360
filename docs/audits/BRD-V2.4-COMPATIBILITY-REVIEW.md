# BRD v2.4 compatibility review and Phase 1 roadmap

**Review date** 10 December 2026

**Recommendation** Approve with Corrections

**Decision sought** Approve the corrected pilot scope after resolving the blocking decisions below. Implementation and live cutover each require explicit approval.

## Decision summary

The RMC trader pilot fits the existing multi-tenant ERP. Keep M04–M10 as the commercial and delivery chain, M07 as the supplier subledger owner, M11 as the customer subledger owner, and M12 as the common posting engine. Use the existing order, PO, trip, challan, invoice, receipt, voucher and evidence IDs as the trace. The pilot is a configurable third-party fulfilment option within that chain. Existing construction materials, owned-fleet dispatch and later project, inventory and plant capabilities retain their own requirements.

Four issues prevent unconditional approval.

1. Approve the principal buy-and-resell model and the permissible supplier invoice and customer invoice evidence. RMC dispatch currently requires a mixer and driver from the active register. Supplier billing requires a posted GRN line for a single PO. Direct-to-site needs an explicit source link and acknowledgement, with a documented third-party transport and correction policy. [v2.4 §§1, 4–5, OD-RMC-01–03][v24] · [Dispatch writer][dispatch] · [Supplier invoices][supbill]
2. Finish supplier payments, advances, TDS-aware allocations and supplier ageing as already-approved v2.2 scope in Phase 1A. Prove buyer bank evidence before it reduces pilot receivables. The current workflow can post a bank receipt before the separate reconciliation step. Reuse both subledgers and the current voucher rules. [v2.2 BR-M07-05–07, BR-M11-01/11/14 and §10.2][v22] · [v2.4 16, 18–19, 22][v24] · [Supplier payment model][payment] · [Receipts writer][receipts]
3. Specify actual cash attribution, realized cost completeness and reversals. An M12 voucher with an order dimension alone cannot establish verified cash, and two records with different IDs may represent the same charge. Existing Profit Leakage intentionally reports incomplete contribution. [v2.4 20–24, §8 and AC-RMC-12][v24] · [v2.3 DIF-P1-01/03][v23] · [Profit projection][profit] · [Posting engine][posting]
4. Resolve release boundaries explicitly. Internal tasks and manual share meet the provider-off pilot. Baseline provider-related criteria, the older unverified-billing exception, deferred paid activation, and v2.2 production service targets each need a documented disposition. Fresh builds pass. Persisted acceptance and signed UAT remain open. [v2.2 BR-M10-01, NFR-01–16 and §§12.1–12.6][v22] · [v2.3 BR-05.4 and OD-04][v23] · [v2.4 §§9–10, 14–16][v24] · [Phase 1 checkpoint][checkpoint]

## Authority and evidence

Reviewed the [v2.2 master DOCX][v22d] and [Markdown][v22], including v2.2 completion and conflict-resolution material retained after the v2.1 text, the [v2.3 DOCX][v23d] and [approved Markdown][v23], and the [proposed v2.4 DOCX][v24]. The older v2.3 Word copy says “Proposed.” The Markdown records the 26 November approval of all six Phase 1 differentiators. Its retained proposed OD-01 wording does not reopen that scope decision. v2.4 is planning material. The original AI v0.1 attachment named in v2.4 was absent from the reviewed repository, so the imported FR/NFR dispositions below trace to v2.4 §§11–12. The original AI AC-01–06 require a source copy and separate future review.

The [implementation plan][plan], [requirement coverage][coverage], [front-to-back integration audit][integration], [finalization checkpoint][checkpoint] and [current differentiator checkpoint][diff] were cross-checked against the working tree. Older entries describe earlier slices. For example, the implementation plan's 9 December paragraph stops at supplier-invoice prerequisites, while current source has forward-charge supplier posting and limited material snapshots. The reviewed working tree includes uncommitted work. Source presence, build evidence, deployment evidence and signed UAT are separate.

## Requirement comparison

**Existing** means the pilot outcome is already specified and principally uses the existing workflow. Verify implementation gaps in Phase 1A. **Extend** adds a bounded requirement to existing services or projections. **New** needs a capability absent from the baseline pilot contracts. **Conflict** needs explicit reconciliation with the approved requirement or a live workflow guard before implementation. **Deferred** remains future scope. Numbered rows refer to the specified v2.4 requirement family. BR/US identifiers and section references point to [v2.2][v22], DIF and BR-0x references to [v2.3][v23], and the proposed IDs to [v2.4][v24].

Of the 30 mandatory functional requirements, 5 are Existing, 17 Extend, 5 New and 3 Conflict. Deferred scope appears in the imported AI, provider and future-phase dispositions below. [v2.4 §§3–6, 9–12, 15][v24]

### Functional requirements

| v2.4 ID | Class | v2.2 / approved v2.3 overlap | Current source and disposition |
| --- | --- | --- | --- |
| RMC-P1B-01 | Existing | P1-M01/M02 and §7.1–7.2 | Existing provisioning, invitation, effective module/scope and licensing. Verify an independent pilot tenant, expiry, branch roles and zero paid connectors. [Platform provisioning][provision] · [Entitlements][entitlement] · [M02 access][access] |
| RMC-P1B-02 | Existing | P1-M03, BR-M03-01, BR-M07-04 | Reuse party/site/contact/product/plant IDs, roles, tax/rate masters and bank controls. Prove inactive and duplicate paths and bank-field masking through direct API and UI. [Master write services][masters] · [Customer overview][masterread] |
| RMC-P1B-03 | Extend | US-M04-01/05, BR-M04-06, P1-M18, DIF-P1-06 | Manual enquiry exists. Add scoped, optional pasted source and human review to the current M04 path. Fix raw-text retention and deletion policy first. [Enquiry creation][crm] · [Guided component][guided] |
| RMC-P1B-04 | New | US-M04-01/05, DIF-P1-06 | Add a local, bounded parser with named field candidates and manual fallback. Confirm relative dates in tenant timezone, explicit unit mapping and ambiguity. Existing guides only give form help. [CRM Angular][crm-ui] · [Guided component][guided] |
| RMC-P1B-05 | Extend | BR-M03-01 and BR-M04-02 | Reuse duplicate and scoped contact/site lookup. Add confirmed matching and source-level deduplication with a reasoned legitimate-repeat path. No automatic merge or inferred identity. [Party/site/contact store][masters] · [Enquiry idempotency][crm] |
| RMC-P1B-06 | Existing | BR-M05-01–07, BR-M06-01/02/05/06, DIF-P1-01 | Reuse quote revisions, customer acceptance, terms and credit checks, signed versions and order snapshots. General charge/slot snapshot and complete margin acceptance remain open. [Quotations][quote] · [Order writer][order] · [Profit projection][profit] |
| RMC-P1B-07 | Extend | US-M07-01–04, BR-M07-02, BR-M08-11 | PO acknowledgement and plant capacity warning are useful starting points. Add effective-dated manually confirmed supplier offer, plant/time window and expiry on the existing commitment path. [PO lifecycle][po] · [Dispatch][dispatch] |
| RMC-P1B-08 | Extend | BR-M06-05/07, US-M07-01/03, DIF-P1-01/02 | PO lines carry order-line links and commercial values. Add allocation to the confirmed plant/slot with revision, concurrent balance guard and supplier-change revalidation. [PO writer][po] · [Order amendments][order] |
| RMC-P1B-09 | Conflict | BR-M08-01–04/10–11, US-M08-02/03 | Current planner requires active mixer and driver on RMC and uses one plant per pour. Define typed external transport and a commitment link per load. Preserve compliance for known vehicles and approval of exceptions. Multiple pours can use the same sales-order line. [Dispatch validations][dispatch-vehicles] · [Trip model][trip] |
| RMC-P1B-10 | Conflict | BR-M08-12, BR-M09-01–03, BR-M10-01, DIF-P1-04 | Quantity-only acknowledgement does not satisfy the persisted buyer verification predicate. Treat supplier reference/acknowledgement separately. Choose accepted proof types and retain clean current evidence + reviewer requirements for builder billing unless specifically reapproved. [Billable predicate][eligible] · [M18 service][docs] |
| RMC-P1B-11 | Extend | BR-M06-03/04, BR-M08-02/07/09/12, DIF-P1-04 AC-10–12 | Reuse reconciliation and events. Add explicit rejected/cancelled measures, confirmed source and dedup at the event/load level. Preserve source unit and corrected lineage. [Delivery reconciliation][recon] · [Trip model][trip] |
| RMC-P1B-12 | Extend | BR-M07-03/09–12, US-M07-09–11, §10.2/A-04 | Design a site-receipt equivalent accepted by M07 matching, or an explicit direct-site location type on an approved GRN. Require PO line and source evidence. Review and approval cannot fabricate received quantity or stock. [GRN writer][po] · [Supplier match guard][supmatch] |
| RMC-P1B-13 | Extend | BR-M06-03–05, BR-M08-07/08, BR-M09-02/03, DIF-P1-04 | Reuse short-close, order amendments, completion controls and invoice reversals. Add direct-site rescheduling, per-load rejected allocation and rules for reopening capacity without editing posted history. [Order][order] · [Dispatch][dispatch] · [Invoice][invoice] |
| RMC-P1B-14 | Extend | P1-M19 incl. BR-M19-05, BR-M18-01, DIF-P1-04 BR-04.5–06 | M19 links evidence, case and invoice hold and requires real credit/replacement references. Extend quantity/amount impact and assigned exception ownership in existing dispute records and exposed worklists. [Quality writer][quality] · [Order overview][overview] |
| RMC-P1B-15 | Extend | BR-M07-01–04/09–12, US-M07-05/10, §10.2 | Registered forward-charge single-PO bill exists with strict ties and unpaid reversal. Add approved site-evidence equivalence, consolidated matching if approved and required charge/exception scope. Align baseline variance policy before rollout. [Supplier writer][supbill] · [Procurement routes][procapi] |
| RMC-P1B-16 | Extend | BR-M07-05/07, US-M07-07/08, §10.2 | Payment and allocation models exist without a corresponding transaction path. Build the baseline M07 payment/advance/TDS/reversal and ageing in 1A, then extend pilot evidence verification, attribution and supplier credits/refunds as policy requires. [Payment configuration][payment] · [Procurement routes][procapi] · [M12][posting] |
| RMC-P1B-17 | Existing | BR-M09-04/05, BR-M10-01–10, §10.2, DIF-P1-04 | Invoice flow reserves verified unbilled challans, sources rates and charges and posts with the shared engine. Reuse. Verify grouping, tax, numbering, lock, duplicate/concurrency and reversal. Supplier payments stay independent. [Eligibility][eligible] · [Invoice writer][invoice] |
| RMC-P1B-18 | Conflict | BR-M11-01/03/11/14, §10.2 | Drafts, allocations, advances, bank reconciliation and cheque clearance exist. Current bank reconciliation applies only to already-posted receipts. Decide how authorized verification precedes pilot balance reduction without changing ordinary posted-receipt rules. [Receipts writer, posting and reconciliation][receipts] · [Open invoices][ar] |
| RMC-P1B-19 | Extend | BR-M07-06/07, US-M07-06/08, BR-M11-01, US-M16-05/07, DIF-P1-03/05 | Reuse open AR and collection promises. Supplier ageing must use M07 subledger. Add consistent disputed/unapplied and owner/next-action views. Treat opt-out and disputes according to approved reminder policy. [Open invoices][ar] · [Promises][promises] · [Reports][reports] |
| RMC-P1B-20 | Extend | BR-M08-10, BR-M14-02/04/11, §10.5, DIF-P1-01 AC-01–03 | Quote/order/dispatch material snapshots, supplier sources and some deduplicated M14 expenses exist. Separate expected, committed, current and realized cost. Verify actual charge coverage, reversals and identity before publishing margin. [Cost evidence][rates] · [Profit projection][profit] · [Expense posting][expense] |
| RMC-P1B-21 | New | §10.5, US-M15-01, DIF-P1-03 | Add a reconciled order cash bridge derived from verified settlements, outflows, allocations and reversals. Existing dashboard and ledger dimensions do not capture proven attributable cash where payments span orders. [Briefing][briefing] · [Voucher engine][posting] · [Receivables][receipts] |
| RMC-P1B-22 | Existing | BR-M09-02/03, BR-M11-08/14, BR-M12-01–03, BR-M19-05, §10.2 | Keep source-specific adjustment and reversal authority. Verify current M10/M11 flows and persist direct-supply/supplier settlement adjustments when approved. A dispute flag is separate from ledger effect. [Invoice][invoice] · [Receipt notes/write-off][receipts] · [M19][quality] |
| RMC-P1B-23 | Extend | DIF-P1-02 AC-04–06, DIF-P1-04 | Expand existing opt-in Order 360. Reuse independently checked source scopes and actual drill-downs. Add AP/payment/cash and distinguish source absence, masked and incomplete aggregates. [Projection][overview] · [Order 360 UI][overview-ui] |
| RMC-P1B-24 | Extend | BR-M15-01–04, BR-M16-01/05, DIF-P1-03 AC-07–09 | Branch-scoped briefing exists. Share authoritative query definitions with reports. Add supplier/cash/plant exceptions, configurable filters and owner links. [Owner briefing][briefing] · [Reports][reports] |
| RMC-P1B-25 | Extend | US-M05-04, US-M07-04, BR-M17-01/04 and DIF-P1-05 AC-13–15 | Quotation click-to-chat uses an expiring/revocable link and consent. Add copy/open audit and approved private resources for other document types. External send/receipt claims need separate approval and evidence. [Quote sharing][quote] · [Consent][promotion] · [Evidence][docs] |
| RMC-P1B-26 | Extend | DIF-P1-06 AC-16–17, DIF-P1-03, BR-M16-01/05 | Existing guidance covers M04/M05. Add role-aware worklist and predefined, scoped questions to current pages with period, freshness and source IDs. No runtime model needed. [Guided UI][guided] · [Briefing][briefing] |
| RMC-P1B-27 | New | BR-M15-01, US-M16-03, P1-M02 approvals, DIF-P1-05 BR-05.4 | Add fixed internal triggers. Prefer an invoice-draft **task** when grouping or reservations need review. Document internal schedules and suppress duplicates. Reuse hosted worker patterns and canonical commands. [Hosted services][program] · [Eligibility][eligible] |
| RMC-P1B-28 | New | v2.2 NFR-07/08/11, P1-M02 audit | Existing invitation/escalation workers are purpose-specific. Add durable fixed-rule run status, retry/disable and manual resolution only after checking for reusable atomic event records. [Worker registrations][program] · [Invitation worker][worker] |
| RMC-P1B-29 | Extend | §7.1, P1-M02/M18, E5-03, DIF-P5-01/04 | Use existing DI, module catalogue, access and M18 adapters. Add typed opt-in capabilities only for approved manual/deterministic tasks. Defer agent tooling and graph execution. [Composition root][program] · [Documents contracts][doc-contract] · [Entitlements][entitlement] |
| RMC-P1B-30 | New | §7.1, BR-M17-05, DIF-P5-04 | API quotas exist, independent of paid provider usage. Pilot needs honest disabled status and deny-by-default behavior with a fake adapter test. Full metered provider budget settlement belongs at actual provider activation unless separately approved. [Tenant request meter][entitlement] · [Promotion][promotion] |

### Non-functional requirements

| v2.4 ID | Class | Comparison and correction |
| --- | --- | --- |
| NFR-RMC-01 | Existing | v2.2 NFR-12, §7.2 and DIF-P1-02/03 scope. Extend the same checks to workers with explicit tenant/branch/actor context and execution-time authorization. Platform operator licence privileges do not confer financial access. [Access][access] · [DbContext filters][db] |
| NFR-RMC-02 | Extend | v2.2 NFR-06/15 and P1-M18, DIF-P1-05 BR-05.2–03. Add pasted-message validation/minimization and field-level permissions, clipped lengths, benign display and source retention. New share links follow M18 and resolve scope on use. [Documents][docs] · [Quotation link][quote] |
| NFR-RMC-03 | Existing | v2.2 §§10.1–10.3, BR-M12-01–03 and DIF-P1-01. Preserve stored decimal precisions, independent AR/AP, original voucher, tax snapshot, reversal and period lock. [Posting][posting] · [Supplier invoice][supbill] · [Invoice][invoice] |
| NFR-RMC-04 | Extend | v2.2 NFR-07/08/11. Build on existing client action keys and vouchers. Prove durable rule replay, competing workers and restart with no duplicate status, invoice draft or send. [Posting][posting] · [Hosted workers][program] |
| NFR-RMC-05 | Existing | v2.2 NFR-05/06/15. Review secure key ring, credential isolation and log redaction in the pilot environment. Existing abstractions do not prove encryption or key management at deployment. [M18 deployment][doc-status] · [Configuration][program] |
| NFR-RMC-06 | Extend | v2.2 BR-M17-05 and §7.1. Zero default and denied activation are pilot requirements. Reservation, settlement, cost quotas and overrides require a named future provider and separate design/sign-off. [API usage][entitlement] · [Promotion][promotion] |
| NFR-RMC-07 | Extend | v2.2 NFR-01–05/09–11/15 and §12. Pilot thresholds may supplement approved targets. Any lower production RPO/RTO or support level requires approved exceptions. Include a database + document + key-ring restore drill. [Current evidence][checkpoint] · [M18 deployment][doc-status] |
| NFR-RMC-08 | Existing | v2.2 §§6.4/6.6 and NFR-13/14, DIF-P1-06. Keep Crystal Glass and test keyboard, assistive access and persisted data. Reconcile v2.4 40–42 px tokens with v2.2 touch target ≥44 px using input hit area where needed. [Theme patterns][theme] · [UI audit][ux] |

### Imported AI proposal trace and deferral

Each FR below is classified at the pilot boundary. Descriptions and numbering come from [v2.4 §§11–12][v24], with canonical code references in the functional crosswalk above. Future provider automation, arbitrary model-driven commands, mass messaging and visual orchestration require separate approval.

| FR | Class / Phase 1B trace | Deferred part |
| --- | --- | --- |
| FR-01 | Extend 03/29 manual source capture | Official inbound connector |
| FR-02 | New 04 deterministic parser and review | General multilingual LLM extraction |
| FR-03 | Extend 02/05 verified party/site match | Automated ambiguous identity resolution |
| FR-04 | Extend 03–05 reviewed draft and dedup | Inbound automation |
| FR-05 | Extend 03–06/26 human review and fallback | Automated clarification |
| FR-06 | Existing 02/06–08 master validations | Live plant/supplier APIs |
| FR-07 | Extend 07–08 plant quote/slot evidence | Plant telemetry |
| FR-08 | Existing 06–08/25 approved workflow and manual share | Automatic sending |
| FR-09 | Existing 09–14 authoritative states | Duplicate aggregate state excluded |
| FR-10 | Extend 09–12 multi-trip third-party reference | GPS/batching |
| FR-11 | Existing 08/13 approvals and revisions | Autonomous renegotiation |
| FR-12 | Extend 24–27 internal exception tasks | Automated external notifications |
| FR-13 | Existing 17/22 invoice draft and corrections | Automatic posting excluded |
| FR-14 | Conflict 18 pre-balance bank verification policy | Bank API and screenshot auto-reconciliation excluded |
| FR-15 | Extend 15–16/20–21 supplier posting and cost | Wider inventory and procurement epics |
| FR-16 | Extend 19/25 ageing and manual reminders | Provider-driven external reminders |
| FR-17 | Extend 20–24 scoped reports | Predictive analytics |
| FR-18 | Extend 24/27 supported exports and internal report | External report delivery |
| FR-19 | Extend 26/29 guided rules and worklists | Conversational assistant |
| FR-20 | Existing 23–24/26 scoped queries and freshness | Natural-language tool selection |
| FR-21 | Existing 04–08/17/27/29 authorized drafts | LLM-originated proposals/execution |
| FR-22 | Extend 29–30 typed capability registration | Specialist agent runtime and configuration |
| FR-23 | Extend 28–30 run audit and fallback | Full execution/token trace |
| FR-24 | New 27 fixed templates | Connector-triggered orchestration |
| FR-25 | Extend 27–28 fixed/manual/scheduled triggers | Generic graph branching |
| FR-26 | New 28 durable task/run history | Node-level pause/resume |
| FR-27 | Deferred 29 preserve contracts | Visual builder |
| FR-28 | Extend 27–29 fixed schema/rule version | Graph publish/rollback |
| FR-29 | Deferred 29–30 preserve contracts | Prompt-to-graph and supervisor |
| AI NFR-01 | Existing, NFR-RMC-01/05 | Apply baseline controls to future adapters |
| AI NFR-02 | Extend, NFR-RMC-02 | LLM-specific injection evaluation |
| AI NFR-03 | Extend, NFR-RMC-04 | Webhook and graph-run durability |
| AI NFR-04 | Extend, NFR-RMC-06/07 | Full per-provider metering |

### Overlap and scope reconciliation

- **RMC-P1B-06/08/20 and DIF-P1-01.** One quotation/order commercial snapshot and one purchase/cost lineage support both. Preserve the quoted estimate and distinguish approved commitment, latest estimate and complete realized cost. [v2.2 BR-M05-01/02 and BR-M06-02/05][v22] · [v2.3 DIF-P1-01][v23] · [v2.4 §§3, 5][v24] · [Cost source][rates] · [Profit projection][profit]
- **RMC-P1B-10–14/17, DIF-P1-04 and M19.** Reuse the canonical trip/challan predicate, approval and dispute lifecycle. Scope the direct-supplier match separately and keep a common reconciliation query for delivered/billed facts. [v2.2 BR-M08-12, BR-M10-01 and P1-M19][v22] · [v2.3 DIF-P1-04][v23] · [v2.4 §4][v24] · [Delivery reconciliation][recon] · [Supplier matching][supmatch] · [Buyer eligibility][eligible]
- **RMC-P1B-19/23/24/26 and DIF-P1-02/03/06.** Order 360, Daily Briefing, reports and predefined queries can use the same scoped definitions, with guidance bound to the relevant existing action. Consolidate definition and record ownership in those services, keeping the screens suited to their workflow. [v2.2 M15/M16][v22] · [v2.3 DIF-P1-02/03/06][v23] · [v2.4 §§5–7][v24] · [Overview][overview] · [Briefing][briefing] · [Reports][reports]
- **RMC-P1B-25/27–30 and DIF-P1-05.** Manual link creation, consent, “share opened” and internal tasks overlap with approved v2.3 capability. Confirm that disabled/zero-budget denial and sandbox metering satisfy this pilot’s NFR-RMC-06 until optional activation is separately approved. Full reservation, settlement and paid override semantics are explicit approval items. [v2.3 BR-05.2–04 and OD-03][v23] · [v2.4 §§6, 9–10, 15][v24] · [Quote share][quote] · [Entitlements][entitlement]

## Existing and proposed workflows

The pilot is a principal purchase and resale sequence, subject to OD-RMC-01. Run fulfilment, supplier AP, buyer AR and physical cash as independent state tracks. A confirmed buyer order establishes the customer commitment under M06. Supplier commercial approval and a confirmed plant slot establish the plant commitment. Each financial event has its own source, authority, evidence, allocation and reversal. [v2.4 §§1–2, 4–5, OD-RMC-01–05][v24] · [Order writer][order] · [PO writer][po] · [M12 posting][posting]

| v2.4 §2 step | Existing workflow | Proposed pilot workflow and gate |
| --- | --- | --- |
| 01 Platform setup | Platform operator grants tenant plan and modules. Tenant staff activate an invitation and enter the allowed branch scope. | Configure pilot capabilities default-off and grant by tenant. Use separate operator and tenant personas. Exercise expiry and resource access directly. [Plan endpoints][provision] · [M02 access][access] |
| 02 Masters | Parties can hold customer/supplier roles. Products, unit, site, rates and contact are reusable. | Link authorized operator-selected records. Verify trade-grade/unit combinations, site ownership, active supplier/plant link, approved bank details and duplicate candidates. [Master sources][masters] · [M03 read store][masterread] |
| 03 Intake | M04 enquiry already collects structured values and supports guided steps. | Paste is optional input. Parse into suggestions for confirmation and save via the existing M04 endpoint. Missing values and ambiguous repeats remain visible. [Enquiry][crm] · [Guidance][guided] |
| 04 Quote | Revisions and customer acceptance feed M06. M05 validates scope, terms and commercial approvals. | Snapshot buyer rate, charges, terms and promised window. Distinguish requested and confirmed windows, with reapproval on material changes. [Quotations][quote] |
| 05 Sales order | M06 checks commercial approval, credit, ordered balance and billable lineage. M07 validates source order/line on PO creation. | Keep M06 commercial state. Model provisional plant allocation and expiry independently, and prevent external commitment or dispatch until the required supplier approvals. Use an approved source-order state for any reservable draft. [Order writer][order] · [PO writer][po] |
| 06 Plant supply | M07 supports PO approval, release, supplier acknowledgement, scoped branch and links to customer line. | Record effective supplier rate, capacity, slot, charges, delivery terms and supplier approval evidence. Split by plant/supplier and atomically reserve remaining quantity. Preserve prior values on replacement and require revalidation. [PO writer][po] · [Dispatch writer][dispatch] |
| 07 Load and dispatch | M08 schedules one plant per pour. An RMC trip requires registered mixer and driver. | Use the same trip lifecycle and order balance. Link each eligible load to its supply commitment/PO line, with known fleet controls or a typed external-carrier path with verified reference and approved minimum documentation. Separate pours can cover different plants. [Fleet guards][dispatch-vehicles] · [Trip model][trip] |
| 08 Acceptance and evidence | M08 capture/review synchronizes M09. Billing requires a completed verified trip, reviewer, acceptable matching receiver proof and no active conflicting invoice reservation. M19 can record quality holds. | Store plant document, site receipt and buyer acceptance as separate evidence roles. Record accepted, rejected, returned, pending and cancelled with reason, timestamp, actor and correction lineage. Reconcile purchase and buyer quantities independently. [Delivery][dispatch] · [Challan sync][challan] · [Eligibility][eligible] · [Quality][quality] |
| 09 Supplier bill | M07 matches to posted GRN lines on one PO. Current posting is registered forward charge and enforces document/receipt balances and approvals. | Accept physical direct-site acknowledgement through approved M07 evidence equivalence. Tie it to PO lines and supplier delivery IDs. A delivery message creates no payable. For consolidated submissions, decide accounting ownership and match scope before widening. [GRN writer][po] · [Supplier matcher][supmatch] |
| 10 Buyer billing | M10 reserves and posts eligible challans with stored rate/tax terms and an M12 voucher. M13 summarizes reporting. | Reuse the billing sequence and existing eligible quantities. Resolve v2.2 BR-M10-01’s approval wording for unverified delivery under approved DIF-P1-04. Pilot acceptance should require verified proof. Only an approved correction may adjust posted amounts. [Eligibility][eligible] · [Invoice writer][invoice] · [GST][gst] |
| 11 Settlement | M11 can draft, post, apply advances, reconcile bank, clear cheques and reverse. M07 has supplier payment entities without a settlement API. M14 posts eligible expenses. | Verify and allocate supplier and buyer flows independently, with payment-before-collection and advances supported. For pilot bank/online receipts verify actual bank evidence before posting or allocation changes outstanding. Retain authorization, reason, withholding, cash allocation, supporting records and reversals. [Supplier payment model][payment] · [AR writer][receipts] · [Expenses][expense] |
| 12 Owner follow-up | Order 360, Delivery-to-Billing Reconciliation, Profit Leakage, owner briefing, reports and promises exist at different depths. | Extend scoped projections with live source drill-downs, supplier due, buyer outstanding, confirmed orders, verified cash, contribution completeness and owner actions. Keep one payable/receivable/cost source per domain. [Order 360][overview] · [Reconciliation][recon] · [Briefing][briefing] · [Promises][promises] |

**Direct supply is compatible with a bounded change.** Use a typed site receipt or a site-acknowledgement match source in M07 after approving ownership, evidence and location rules. It should create a trace of the supplier’s physical delivery and the receiving party’s acknowledgement, with zero warehouse movement and no inferred opening stock. Keep the supplier’s invoice reference and delivery document separate from the builder challan and builder invoice. Use normalized supplier/branch/document keys, PO-line remaining capacity and immutable adjustments. Quantity acknowledgement alone cannot satisfy the current M10 proof predicate. The same trip should support independent purchase and sales allocations, including circumstances where a valid rejection changes only one side. Define whether a replacement frees or consumes a commitment and where authorized commercial claims go. [v2.4 RMC-P1B-08–15, AC-RMC-06–09][v24] · [v2.2 BR-M07-03/09–12 and BR-M08-07/10–12][v22] · [M07 matches][supmatch] · [M10 eligibility][eligible] · [M19 cases][quality]

### Financial reconciliation of the golden example

Assume v2.4 §8’s illustrative 50 m³ M25 order is fully verified and billed, buyer rates are ₹4,500/m³, supplier rates ₹4,000/m³, and ₹5,000 is separately incurred and paid. Ignore tax only for this fixture. Reconcile invoices, receipts, expenses, payment allocations and voucher IDs. [v2.4 §8 and AC-RMC-12][v24] · [v2.2 §10.2/10.5][v22] · [M12][posting] · [Current cost projection][profit]

| Stage | Customer outstanding | Supplier outstanding | Net cash invested | Realized contribution |
| --- | ---: | ---: | ---: | ---: |
| Both invoices and direct expense recorded, expense paid | ₹225,000 | ₹200,000 | ₹5,000 | ₹20,000, 8.89% given complete evidence |
| Two ₹100,000 supplier payments verified and allocated, ₹100,000 buyer receipt verified and allocated | ₹125,000 | ₹0 | ₹105,000 | ₹20,000, 8.89% |
| Final ₹125,000 buyer receipt verified and allocated | ₹0 | ₹0 | −₹20,000, equivalent to ₹20,000 cash surplus | ₹20,000, 8.89% |

Use net-of-tax eligible revenue and actual attributable direct cost for contribution. Use verified cash paid minus received for cash invested, applying the sign of reversals. TDS, bank charges, tax liability, advances, write-offs, refunds and unallocated or shared payments need explicit definitions. A posted invoice or withholding entry contributes zero actual bank cash until the relevant cash event. Returns of 2 m³ require independent buyer-billable and supplier-payable decisions. If actual supplier or other required charge evidence is missing, show contribution as incomplete. The current supplier projection intentionally omits realized contribution and does not prove full charge coverage. [v2.4 RMC-P1B-18–22 and §8][v24] · [Receivables][receipts] · [Cost projection][profit] · [AR balances][ar]

## Module-wise impact and estimated complexity

Ratings are relative engineering and QA complexity. Low is verification or tightly scoped configuration. Medium includes a bounded workflow/API or projection. High crosses transactional boundaries, financial controls or multiple role-specific workflows. Existing M01–M19 coverage remains an independent Phase 1A exit gate. [v2.4 §§3–7, 15][v24] · [v2.2 Phase 1 modules and dependencies][v22] · [v2.3 §2][v23] · [Phase 1 coverage][coverage] · [Integration inventory][integration] · [Angular route inventory][routes]

| Module and pilot requirement | Existing entry point and reuse | Impact and complexity |
| --- | --- | --- |
| M01 Tenant Onboarding · 01, 29–30 | Platform tenant provisioning and tenant setup. [Platform endpoints][provision] · [Setup endpoints][setup] | Verify plan, feature defaults, expiry and branch setup. Low. |
| M02 Identity & Access · 01, 06, 08, 25–30 | Effective permissions, scoped authorization, approval tasks, audit and provider-specific invite/escalation services. [M02 access][access] · [Program][program] | Validate role matrix, delegation, separation and authorization of background actions. Medium. |
| M03 Masters · 02, 05, 07 | Party/site/contact and catalog/tax/rates. [Master writer][masters] · [M03 read store][masterread] | Reuse identities and M03 bank data protections, verify plant/supplier, buyer/site and UOM. Medium. |
| M04 CRM & Leads · 03–05, 26 | Enquiry writes, dedup and guided entry. [M04 writer][crm] · [M04 page][crm-ui] | Add optional operator-reviewed intake with manual entry available when parsing is inactive or ambiguous. Medium. |
| M05 Quotations · 06, 25, 26 | Revisions, issue/acceptance, links and guided forms. [M05 store][quote] | Verify rates, permitted charge and slot snapshots and revocable manual share. Medium. |
| M06 Sales Orders · 06–14, 20–23 | Confirmation, credit, amendments, line balances and Order 360. [Order writer][order] · [Order overview][overview] | Carry supply commitments through existing line lineage, and extend read-only cross-domain projection. High. |
| M07 Purchase Orders & Procurement · 07–08, 12, 15–16, 19–23 | PO, GRN, supplier invoice match, post and reverse. Payment entities exist without settlement endpoints. [M07 endpoints][procapi] · [PO store][po] · [Supplier posting][supbill] · [Payment model][payment] | Phase 1A completes supplier settlement, AP ageing and reversal coverage. Phase 1B adds approved direct receipt equivalence and source lineage. High. |
| M08 RMC Dispatch & Delivery · 07, 09–14, 20 | Pour/trip and vehicle scheduling, receiver evidence review and attribution. [Dispatch writer][dispatch] · [Trip entity][trip] | Add external carrier path and purchase/delivery evidence links, approved quantity and correction states. High. |
| M09 Delivery Challans · 10–14, 17 | Current trip synchronizes challan and feeds invoice eligibility. [Challan sync][challan] · [Eligibility][eligible] | Verify evidence and independent buyer quantities and defined correction paths. Medium. |
| M10 GST Invoicing · 13–14, 17–18, 22 | Draft reservation, approval/post, supplier-independent bill and reversals. [Invoice writer][invoice] | Reuse existing guards, verify evidence, group scope, tax and exception policies. Medium. |
| M11 Receivables & Collections · 18–19, 21–22 | Receipts, advances, credit/debit, approved write-off, promises, bank reconciliation. [AR writer][receipts] · [Open balances][ar] · [Promises][promises] | Pilot bank proof gate before balance effect, source-backed cash allocation, permission and reversal tests. High. |
| M12 Accounting · 15–22 | Shared mapping/posting engine with fiscal controls and vouchers. [Posting engine][posting] | Reuse canonical postings with approved source and mappings. Reconcile multi-order settlement allocations. High. |
| M13 GST Compliance · 15–18, 22 | Output register/reporting. ITC fields in workspace remain placeholders pending reconciliation. [GST read store][gst] | Complete baseline input reporting from eligible M07 evidence and M12 values. Verify independent tax acceptance. High. |
| M14 Expense Management · 20–22 | Approved expense posting and evidence. [Expense posting][expense] · [Profit projection][profit] | Attribute paid charges using verified cash evidence, independent cost recognition and source dedup. Medium. |
| M15 Dashboards · 19–24, 26–28 | Scoped dashboards and daily action briefing. [Briefing][briefing] | Add supplier, cash, plant, exceptions and assignment using shared projection definitions. Medium. |
| M16 Reports · 19–24, 26 | Report endpoints/projections and exports. [Reports][reports] | Align ageing, date cutoffs, drill-down and export filters with Order 360 and briefing. Medium. |
| M17 Promotions & Consent · 25, 29–30 | Promotion and consent with existing communication controls. [Promotion][promotion] · [Quote share][quote] | Keep consent rules and manual share scope. Verify zero paid provider calls and audit semantics. Medium. |
| M18 Secure Evidence · 03, 10, 14, 25, 29 | Attachment and secure-link contracts, gated clean asset reads. [M18 contracts][doc-contract] · [M18 service][docs] | Extend evidence roles and links cautiously, with quarantine, scope, retention and audit. Medium. |
| M19 Quality & Disputes · 13–14, 22–24 | Cases link evidence and holds to delivery/invoice and require actual resolution references. [Dispute writer][quality] | Extend reason taxonomy, owner and independently approved financial consequences. Medium. |

## Architecture, storage, API and authorization

Keep the Angular routed shell and .NET modular monolith on PostgreSQL. Use existing command handlers, scoped repositories, voucher engine, M18 adapter seams and tenant entitlements. For a fixed-rule job, consume authoritative source IDs and versions. Reuse any transaction-safe event record that can prove the trigger. If none meets that need, add the smallest durable event/run record required for deduplication and replay. Use a unique tenant/rule/version/source key, execution-time scope checks, lease/retry limits, failure reasons, pause/disable and an operator-owned dead-letter workflow. Paid connector calls, generic workflow graphs, arbitrary execution and LLMs belong to separately authorized scope. [v2.4 RMC-P1B-27–30, NFR-RMC-01/04/06–08 and §§9–10][v24] · [Composition root][program] · [M18 contracts][doc-contract] · [M12 transactional posting][posting]

| Area | Existing contract and storage | Conditional additive impact after approval |
| --- | --- | --- |
| Commercial and delivery | Existing quote/order revisions, PO line source links, pour/trip and challan, GRN lines. [Order][order] · [PO][po] · [Trip][trip] · [M07 matcher][supmatch] | Persist plant commitment snapshot, expiry and confirmation provenance. Link load to a PO or commitment line with commercial scope and immutable source evidence. Add typed direct-site acknowledgement or extend GRN source semantics without stock movement. Keep source-specific unit precision and one server-side conversion policy if needed. Introduce FK/uniqueness, conditional constraints and locking by affected line for concurrent commitments and allocations. |
| AP, AR and ledger | Supplier header/line, payment and allocation entities, M11 receipts/allocations and M12 vouchers. [M07 model][payment] · [M07 routes][procapi] · [M11][receipts] · [M12][posting] | Fit supplier settlement into M07 tables where possible, with posting links, source-reference normalization and versioned allocations where missing. Design pre-post evidence for eligible pilot bank channels and source lineage sufficient for cross-order payments. Preserve decimals, historical net/gross tax and period state. Use canonical domain commands and permission checks, separate create/verify/post/reverse rights where approved. |
| Reports and projections | `GET /api/v1/m06/orders/{orderId}/overview`, dashboard and reports. [Order 360][diff] · [Briefing][briefing] · [Reports][reports] | Add source IDs, privileges, currency, cutoff, allocation status, incomplete/unknown status and drill-downs. Apply whole-source scope to totals and cost data. Export the same restricted model. Add targeted indexes only after checking query plans on scoped UAT data. |
| Intake, evidence and share | Existing M04 routes, M18 asset metadata, antivirus status, share tokens and M05 click-to-chat. [CRM][crm] · [Evidence service][docs] · [Quote share][quote] | Pasted text must be bounded, safe to render, minimized and separately governed. Persist only approved provenance and confirmed fields. Add token purpose, scope, expiry, revocation and reuse existing document routes when semantics match. Audit internal link actions without asserting external delivery. |
| Tasks and automation | M02 invitation/escalation and onboarding delivery workers use hosted services. [Worker registrations][program] · [Worker code][worker] | Add fixed-rule task definitions and durable run state where no existing source supports it. Authenticate service principals and enforce tenant/branch/specific action at execution, even after entitlements change. No payment transfer or financial post from an intake, upload or delivery event. |

**Authorization impact.** Build capabilities on M02 effective grants and M01 entitlements. Confirm roles and approvals for supplier bank review, site acknowledgement, evidence review, settlement verification/post/reversal, dispute resolution, cost, reports and automation administration. Require the same scope checks on list/detail, links, exports and workers. M07 write roles must also meet branch and PO ownership checks. Apply `global.view_cost` plus complete underlying source scopes to protected cost totals, including inferred values from counts, errors or CSV. Users with multiple authorized roles remain individually attributable and subject to configured segregation. The platform operator stays within licence/setup authority. [v2.4 §1.1, NFR-RMC-01 and AC-RMC-17][v24] · [M02 access][access] · [Tenant entitlements][entitlement] · [Order 360 source filtering][overview] · [Context filters][db]

**Schema baseline.** The existing foundation added M06–M17 transactions. Later migrations added M12 mapping/posting links, M08 independent evidence review, M18 secure evidence, M19 disputes, M10 reversals, M10/M11 financial completion and schema/write-off alignment. Current repository head `20261209080511_P1M07SupplierInvoicePosting` adds nullable `RecordedByUserId`, `SubmissionFingerprint`, `ConfirmedPurchaseCostsJson` and `MaterialCostEstimateJson`. Offline EF reports no model drift. That validates model/snapshot alignment only. The previous checkpoint recorded an earlier observed live head `20261208083500_P1M11ApprovedWriteOffAndPermissions` with 22 migration rows. Current live head and grant state are unverified. Current owner instructions for the existing M07 change use deploy then verification, with guarded rollback kept separate. For future approved deltas, preserve prior data, use nullable compatible storage and label missing historical evidence unknown. Validate deployment against the previous head and current head in an isolated database. Prepare reviewed owner-run EF/PostgreSQL deployment, verification and guarded rollback scripts if implementation is approved. [Migration history][migrations] · [EF snapshot][snapshot] · [M07 migration][m07-migration] · [M07 manual deployment][m07-sql] · [Prior checkpoint][checkpoint]

### Low-cost operation, future phases and Crystal Glass

- **Provider-off and cost.** Use a provider-off tenant, manual click-to-chat and local deterministic parsing. Require zero calls to paid AI, messaging and workflow adapters for the pilot. Verify at the adapter boundary, including startup, failed and retried jobs. Simulate cap-denial with a fake adapter. API request quotas are separate. Existing account email/invitation mechanisms require their own approved configuration and measurement. Host, database, documents, malware scanning, key storage, backups and staff operations still cost money. Agree caps, pilot volumes and a measured reporting period. [v2.4 RMC-P1B-25–30 and §§9–10][v24] · [v2.3 BR-05.4 and OD-03][v23] · [Entitlements][entitlement] · [Program][program] · [M18][docs]
- **Phase 2.** Keep E2-01–10 and DIF-P2-01–06. Direct site remains a delivery destination/source type, so later inventory can add physical stock receipts and movements without treating historical site acknowledgements as stock. Preserve canonical units, plant, commercial IDs, invoices, locale/currency, licence boundaries and subscription data ownership. [v2.4 §15][v24] · [v2.2 Phase 2][v22] · [v2.3 Phase 2][v23] · [PO and receipts][po] · [Tenant entitlements][entitlement]
- **Phase 3.** Keep project/BOQ/WBS, execution, contractors/RA, variations and project profitability. Project dimensions can later join the current customer/site/order/expense/voucher chain without forcing a project to place an order. Preserve existing transaction identities, while future cost codes expand dimensional analysis. [v2.4 §15][v24] · [v2.2 Phase 3][v22] · [v2.3 Phase 3][v23] · [Order][order] · [M12][posting]
- **Phase 4.** Preserve drawings, RFIs, quality, safety, equipment and closeout. Delivery evidence and PO/billing disputes use typed links, so document and quality lifecycles can independently grow. Retain secure document identity, revision and scope semantics. [v2.4 §15][v24] · [v2.2 Phase 4][v22] · [v2.3 Phase 4][v23] · [M18][docs] · [M19][quality]
- **Phase 5.** Preserve official messaging, AI, fleet GPS and batching, offline sync and future workflow studio. Manual and deterministic capabilities use typed application commands so future authorized providers/agents can start read-only, then propose drafts and progress to bounded actions. Design ownership/version/idempotency and audit now where needed for current data. Store supplier provenance independently of known fleet references. Validate cost budgets, opt-in, approval and kill switches before any acceleration. [v2.4 §§9, 11–12, 15][v24] · [v2.2 Phase 5][v22] · [v2.3 Phase 5][v23] · [Trip][trip] · [App composition][program]
- **Carbon & Copper Crystal Glass.** Extend the existing shell, drawer, data-table, guided form, banners and action patterns. Keep human-readable names, source/status badges, historical “unknown” states, tenant/branch selection, aligned actions, correct focus after navigation, in-progress save state, clear success/failure messages and repeat-submit protection. Use a consistent 44 px touch target for key actions where v2.4 §7 proposes tighter 40–42 px controls. Exercise keyboard, reduced motion, contrast, desktop and mobile layouts. [v2.4 §7 and AC-RMC-19][v24] · [v2.3 AC-16–17][v23] · [Global styles][theme] · [Crystal Glass audit][ux] · [Guided UI][guided] · [Order 360 UI][overview-ui]

### Screen coverage for v2.4 §7

These are current route entry points and proposed deltas. Verify loading, empty, errors, permissions, disabled reasons, keyboard focus and field validation across the approved screen inventory. Internal route prefixes are stable technical identifiers. Visible navigation uses business names. [v2.4 §7 and AC-RMC-19][v24] · [Angular routes][routes] · [Crystal Glass audit][ux]

| Proposed workspace | Current Angular entry and pilot delta |
| --- | --- |
| Platform Admin / tenant wizard | `/setup/platform`, `/setup/create`, `/setup/plans`, `/setup/wizard`. Reuse licence and invitation actions with effective access and verified focus/feedback. [Setup routes and labels][setup-fields] · [Platform endpoints][provision] |
| Owner Dashboard / Daily Briefing | `/m15/dashboard`. Extend with due timeline, verified cash and supplier/source exceptions under the same filters. [Briefing][briefing] |
| Quick Intake / Enquiry | `/m04/enquiries`. Add optional inline source and editable suggestions in the same draft flow. [CRM UI][crm-ui] |
| Customer & Site 360 | `/m03/customer-360`, `/m03/sites`. Reuse current identity and scoped credit/order/receivable information. [Master reads][masterread] |
| Plant & Supplier | `/m03/plants`, `/m03/suppliers`, `/m03/supplier-bank-accounts`. Verify masking and link existing POs/bills with bounded commitment data. [Master sources][masters] · [Procurement][procapi] |
| Quotation / Order | `/m05/quotations`, `/m06/orders`. Keep approved forms, rates, terms and separate plant state. [Quotations][quote] · [Orders][order] |
| Supply Instruction / PO | `/m07/procurement`. Extend PO drawer with commitment and approved manual instruction/share. [PO writer][po] |
| Dispatch & Delivery | `/m08/dispatch`, `/m09/challans`, `/m19/quality`. Keep current trips, challans/evidence and case actions. Add approved carrier and direct-site decisions. [Dispatch][dispatch] · [Challan][challan] · [Quality][quality] |
| Supplier Bill & Payment | `/m07/procurement`. Current bill is attached to the PO. Settlement and supplier overview belong in the same procurement experience. [M07 endpoints][procapi] |
| Builder Invoice & Receipt | `/m10/invoices`, `/m11/receipts`. Reuse eligible invoice, receipt/advance and approved posting/reversal with the pilot evidence control. [Invoice][invoice] · [Receipt][receipts] |
| Order 360 | `/m06/orders`, Order 360 action. Add permitted AP, cash and source drill-downs to the same view. [Order 360 UI][overview-ui] |
| Collections / Reports | `/m11/receipts`, `/m16/reports`. Reuse promises and ageing, and close scoped AP/AR and statement/share gaps. [Promises][promises] · [Reports][reports] |
| Automation & Settings | Existing admin and briefing surfaces provide role/configuration and task entry points. No general rules history screen established. Add an approved bounded operator surface only after task/run ownership and permissions are defined. [App routes][routes] · [Worker patterns][program] |

## Financial and accounting risk register

| Risk and severity | Exposure confirmed by the review | Corrective control and decision owner |
| --- | --- | --- |
| F1 Critical · Wrong invoice party or title | A supplier-facing obligation and buyer-facing invoice assume a trading principal. v2.4 considers a commission model. M07 and M10 post opposite commercial obligations. | Product owner and accountant approve principal model, title/risk transfer, buyer and supplier invoice parties and eligibility. Agency requires a new scope decision. [v2.4 OD-RMC-01][v24] · [Supplier posting][supbill] · [Buyer billing][invoice] |
| F2 Critical · False payable, false stock or excess invoice | Existing M07 requires a posted receipt under one PO. Current M10 uses verified buyer evidence independently. | Operations and accounts approve direct-site source type, evidence, reviewer and per-side remaining quantity. Test split loads, cross-plant, legitimate repeated reference and competing allocations. [v2.4 09–15 and OD-RMC-03][v24] · [Supplier match][supmatch] · [Buyer eligibility][eligible] |
| F3 Critical · AR reduced by screenshot or unresolved bank evidence | M11 reconciliation accepts posted receipts. Open balances derive from posted allocations. A reconciliation label has no retrospective prevention effect. | Accountant approves a pilot pre-post control with payment method, verification actor, protected bank proof/reference and scoped dedup. Preserve independent cheque clearance and current receipt rules for other tenants. [v2.4 18, AC-RMC-11 and OD-RMC-05][v24] · [Receipt writer][receipts] · [AR][ar] |
| F4 Critical · AP/advance/TDS amounts or reversals unsupported | Supplier payment/allocations are modeled. Current API registers supplier invoice and reversal with matched receipt evidence. Supplier invoice reversal excludes applied payments. | Finance agrees supplier advance liability/asset treatment under existing approved accounting, invoice and payment locks, withholding, reconciliation, verification, refund/reversal order and duplicate reference treatment. Close approved baseline settlement in 1A. [v2.2 BR-M07-05–07 and §10.2][v22] · [v2.4 16/22][v24] · [Payment config][payment] · [M07 API][procapi] · [Current reversal][supbill] |
| F5 High · Incorrect tax or unsupported ITC claim | Existing supplier writer covers registered forward charge and ITC decision. M13 currently returns placeholder ITC values. | Accountant specifies scope and acceptance for input credit, ineligible tax, place of supply, rounding, withholding, adjustments, withholding evidence and supported document types with existing configuration. Reconcile M07, M10, M12 and M13 separately. [v2.2 §10.2 and M13][v22] · [v2.4 OD-RMC-05][v24] · [Supplier tax validation][supbill] · [GST workspace][gst] |
| F6 High · Wrong purchase rate or loss misstatement | M07 has strict PO-rate variance handling, v2.2 BR-M07-02 calls for configured variance against historical purchase rate, and M08 material snapshot can use frozen quote/order history while BR-M08-10 refers to agreed plant PO rate. | Product owner and procurement distinguish approval benchmarks and three displayable rates. Define historical advisory/approval threshold, strict PO invoice match and plant-rate snapshot. Preserve original attributable estimates. [v2.2 BR-M07-02, BR-M08-10][v22] · [v2.3 DIF-P1-01][v23] · [Purchase source][rates] · [Supplier review][supbill] |
| F7 High · Duplicate cost, false realized margin or false cash | Current cost projection filters some duplicate charges and knows when cost evidence is incomplete. A payment may cover more than one order. Posting cost and settling cash are different events. | Finance approves cost coverage rules and stable cross-source charge identity. Classify actual net-of-tax cost and verified cash independently, account for eligible tax and bank charges appropriately, and reconcile signed shared allocations and reversals. [v2.4 20–24 and §8][v24] · [Profit projection][profit] · [Expenses][expense] · [Posting][posting] |
| F8 High · Improper rebill, payable change or closed-period edit | M10/M07 reversals and M19 holds are independent. A dispute has no automatic financial effect. | Finance and operations define ordered correction/reopen workflow, approved credit/return authority and fiscal period treatment. Test closed periods and adjustments beside original vouchers. [v2.4 13–14, 22 and OD-RMC-02/03/05][v24] · [Quality][quality] · [Invoice][invoice] · [Posting][posting] |
| F9 High · Restricted values inferred through summaries or exports | Order 360 separately checks source permissions and uses whole-source grants for sensitive aggregates. New AP and cash links could expose cross-branch data. | Security owner approves producer/consumer scope matrix and exercise disabled, limited, own, plant, branch, foreign tenant, exports and expired links. [v2.4 NFR-RMC-01/02, AC-RMC-17][v24] · [Order 360][overview] · [M02][access] |
| F10 High · False ageing or an inappropriate reminder | M11 can capture a payment promise. AP ageing and payable due are incomplete. Share records an internal action. | Finance approves due-date start, cutoffs, disputed/unapplied handling, priority and suppression. Product owner approves consent, user-triggered link semantics and reminders. [v2.4 19, 24–25 and AC-RMC-13][v24] · [Promises][promises] · [Reports][reports] · [Quote share][quote] |

## Missing requirements and recommended corrections

Resolve and record these in product decisions after this review. Phase 1A dates and acceptance remain subject to the existing approval record. [v2.4 §§15–16][v24] · [v2.2 completion and conflict rules][v22] · [v2.3 approval record and open decisions][v23]

| Decision | Required correction or acceptance evidence before approval | Decision owner |
| --- | --- | --- |
| OD-RMC-01 | Document principal/trader contract, location and title transfer, actual supplier/buyer invoice parties, and who acknowledges delivery and can approve rejected loads. Require authenticated representative documents with sensitive fields obscured in UAT. [Supplier bill][supbill] · [Customer invoice][invoice] | Product owner, trader, accountant |
| OD-RMC-02 | Specify effective-dated buy/sell rates and charge identity, minimum loads, minimum-bill rules, expiry, cancellation, rescheduling/replacements, tolerance and who approves each deviation. Split commercial confirmation, provisional slot, confirmed plant and approval-to-release. Document valid PO rate and historical variance paths separately. [PO][po] · [Order][order] · [Dispatch][dispatch] | Trader, procurement, finance |
| OD-RMC-03 | Approve RMC external transport controls, receipt/evidence type, optional and required documents, who verifies each side, normalization/replay keys and the approved correction path for external references, shortage and rejects. Preserve acceptance evidence even when one side is disputed. State what consolidation is actually in scope and how allocation reconciles. Resolve v2.2 BR-M10-01 versus current verified-source billing and DIF-P1-04 in writing. [Supplier matching][supmatch] · [Evidence review][dispatch] · [Eligibility][eligible] | Operations, finance, product owner |
| OD-RMC-04 | Approve credit/advance controls, payment priority, separate authorization by action, branch/plant scopes, due date derivation, multi-person review exceptions and explicit owner/next-action SLA on disputes and dues. One user holding several roles still follows M02 approval rules. [M02][access] · [AR writer][receipts] · [Quality][quality] | Trader, accountant, security |
| OD-RMC-05 | Define channel-specific bank verification, partial payments, duplicate-reference scope, advance/refund/cancellation order, posted-correction timing, numeration, GST/ITC/TDS and charge attribution. For margin, specify coverage/closure and period or snapshot treatment. For cash, define verified date, gross/net, multi-order allocation and a separate unallocated amount. Set GSTR report acceptance and reconcile approved opening balances only at cutover. [M07][supbill] · [M11][receipts] · [M12][posting] · [GST][gst] · [Profit leakage][profit] | Accountant, product owner |
| OD-RMC-06 | Enumerate roles/permissions, opt-ins, raw-message retention/erasure, masked bank fields, link recipients, expiry, revoke practices and in-app reminder policy by dispute/payment/consent state. Form controls must show saving, persisted outcome, authorization denial and field-level validation through Crystal Glass. [M02][access] · [M18][docs] · [Share][quote] · [UI audit][ux] | Tenant admin, trader, security |
| OD-RMC-07 | Approve pilot language/date/timezone/unit patterns, deterministic fallback and training. Fix the initial rule list, action ownership, dedup boundary, retry bounds, kill switch, recovery and manual operation. Resolve v2.2 NFR-16 implications with approved v2.3 BR-05.4/manual share and proposed no paid dependency. Keep future official messaging acceleration under separate approval. [CRM UI][crm-ui] · [Workers][program] · [Consent][promotion] | Product owner, engineering |
| OD-RMC-08 | Set sample size, per-workflow baseline measures, coverage targets, cost per order limit, support owner, retention, backup/restore RPO/RTO and load/performance targets. Treat v2.2 NFR and service targets as baseline until explicitly resolved. Publish persistent evidence from isolated UAT. [Phase 1 checkpoint][checkpoint] · [Crystal Glass audit][ux] | Trader, engineering, QA, release approver |
| OD-RMC-09 | Approve exact Phase 1B IDs and accepted corrections. Close 1A and approved v2.3 coverage or record explicit authorized exceptions. Require later implementation and live-cutover authorization, accountant reconciliation and signed UAT. [Implementation sequence][plan] · [Current differentiators][diff] · [Phase 1 coverage][coverage] | Product owner, trader, accountant, release approver |

## Phase 1 roadmap and implementation estimate

The estimate is **15–28 engineering and QA person-weeks** from approved scope, including focused regression and evidence gathering. It excludes external approval lead time and production rollout. It assumes one pilot tenant, approved principal/direct-site terms, available representative data, no new financial engine or provider, and the current Phase 1 slices and migration chain remain reusable. Consolidated cross-branch/AP invoicing, new statutory flows, broad workflow automation or significant latent baseline defects require re-estimation. These are review estimates pending agreed acceptance and prioritization. [v2.4 §15][v24] · [Current plan][plan] · [Phase 1 coverage][coverage] · [Differentiator status][diff]

| Package | Scope and dependency | Complexity and effort | Exit evidence |
| --- | --- | --- | --- |
| 1A · Baseline stabilization | Reconcile M01–M19. Prove applicable tenancy, licence/permissions, navigation and state feedback. Verify M07 matched posting and material snapshots, and close approved M07 settlements/ageing, M13 input report bridge and other known baseline gaps. Finish and verify the v2.3 order **DIF-P1-02 → 04 → 01 → 03 → 05 → 06**. | High, 5–10 person-weeks | Persisted baseline journeys, exact v2.2 and v2.3 acceptance evidence, scoped logs/financial reconciliation, owner-run SQL verification, and product-approved disposition of prior gaps. [v2.2][v22] · [v2.3][v23] · [Coverage][coverage] · [M07 module][m07] · [Differentiators][diff] |
| 1B.1 · Scope and finance design | Owner/accountant confirm operating and invoice parties, evidence, direct-site liability, credit, customer bank gate, settlement and cost. Review smallest additive changes and approve trace, seeds and permissions. | Medium, 1–2 person-weeks | Signed decisions OD-RMC-01–09, source/evidence map, no duplicated engine and approved phase boundaries. [v2.4 §§15–16][v24] · [Scope gates][access] · [Posting engine][posting] |
| 1B.2 · Direct supply and finance | Implement approved structured/manual core first. Link commitments, third-party loads and evidence, approved matching and independent customer/supplier bills. Add only the pilot payment/evidence/cash changes that baseline already-proven flows cannot cover. | High, 4–7 person-weeks | Persisted AC-RMC-05–12, reconciliation to subledgers and vouchers, multi-trip/partial/reversal and no stock duplication. [Dispatch][dispatch] · [M07][supbill] · [Buyer eligibility][eligible] · [M11][receipts] |
| 1B.3 · Owner operations | Expose sourced AP, AR, contribution and cash in existing projections. Add scoped tasks, optional manual paste parser, approved share coverage and minimal provider-off automation. | Medium–high, 3–5 person-weeks | AC-RMC-03–04 and 13–16, dedup/retry/kill tests, identical scoped filters and manual fallback. [Order overview][overview] · [Briefing][briefing] · [CRM][crm] · [Workers][program] |
| 1B.4 · Persistent release acceptance | Run all AC-RMC and baseline regression, real browser and role journeys, restore and measured load/cost tests. Record the representative trader reconciliation and an operations runbook. | Medium–high, 2–4 person-weeks | Trader, accountant, engineering/QA and release authority sign. Live cutover remains a separate decision. [v2.4 §§13–16][v24] · [Existing verification gates][checkpoint] |

## Regression and acceptance evidence

### Verified in this review

| Check | Current result and scope |
| --- | --- |
| .NET Release build | Passed, zero warnings and errors. `dotnet build backend/Berynx.Construction360.slnx -c Release --no-restore -p:BaseOutputPath=bin/Brd24Review/`. |
| NUnit | 206 passed from the current Release build, run with `--no-build --no-restore -p:BaseOutputPath=bin/Brd24Review/` against `Berynx.UnitTests`. |
| Financial HTTP authorization | 31 passed from the current Release build using `--filter FullyQualifiedName~FinancialEndpointAuthorizationTests` against `Berynx.IntegrationTests`. Anonymous access cases only. |
| Angular production build | Passed via `npm.cmd run build`. Six component stylesheet budget warnings for M02, M04, M06, M19, Tenant Setup and the tenant licence panel. |
| Angular component/unit tests | 110 passed across 32 files using `npm.cmd run test -- --runner-config .angular/supplier-invoice-vitest.config.mts`. |
| EF schema consistency | Offline `dotnet ef migrations has-pending-model-changes` with the Release build found no pending model changes. |
| PostgreSQL persistence and financial integration | **PENDING.** `BERYNX_TEST_POSTGRES` was unset. Requires an owner-configured disposable localhost PostgreSQL database with a name ending in `_test`. No connection or SQL executed. The previous 52 isolated PostgreSQL tests and 93 frontend tests in the checkpoint are historical. [Historical evidence][checkpoint] |
| Current browser, restore, provider and signed UAT | **PENDING.** Earlier live walkthrough and migration evidence are historical. No current persistent browser, failover/restore, adapter-call or trader sign-off evidence was generated in this read-only review. [Checkpoint][checkpoint] · [Differentiator gates][diff] |

### Approved v2.3 baseline regression

Run all 17 approved criteria under their actual requirements, in the sequence in the current plan. Existing code or pure tests may cover individual paths. The full acceptance suite remains pending. [v2.3 acceptance and approval][v23] · [Approved order][plan] · [Current differentiator evidence][diff]

| Order and criteria | Required regression |
| --- | --- |
| DIF-P1-02 · AC-04–06 | Verify all source drill-downs, branch/plant/own permissions, cost-hidden and incomplete states. [Overview][overview] |
| DIF-P1-04 · AC-10–12 | Reconcile planned, dispatched, verified, disputed and invoiced quantities. Test missing/unclean proof, duplicate challans, reversals and exception ownership. [Reconciliation][recon] · [Eligibility][eligible] |
| DIF-P1-01 · AC-01–03 | Freeze cost snapshots, reconcile matched purchase costs and controlled estimates, exercise variance and billing/expense cause attribution with restricted roles. [Cost evidence][rates] · [Profit][profit] |
| DIF-P1-03 · AC-07–09 | Validate action categories, same-day/period cutoffs, filtered source links and access-incomplete numbers. [Briefing][briefing] |
| DIF-P1-05 · AC-13–15 | Verify scoped/expiring/revocable links, consent, document types, share action and permissions for follow-up. [Quote sharing][quote] · [M18][docs] |
| DIF-P1-06 · AC-16–17 | Validate required guided surfaces, identical permissions and validation, draft preservation and configured role defaults. [Guided UI][guided] · [Current rollout][diff] |

### Proposed v2.4 pilot acceptance suite

All acceptance tests below trace to [v2.4 §§13–14][v24]. Run on representative approved fixtures after scope approval. Browser tests must use real routes and reloads. Use parallel submissions and direct API assertions for controls that the UI alone cannot prove.

| Criterion | Acceptance test and current baseline |
| --- | --- |
| AC-RMC-01 | Provision a second tenant, verify licence/expiry, invite and effective branch/role with pilot modules and connectors default-off. Confirm platform tenant setup cannot access routine financial content. [Provisioning][provision] · [M02][access] |
| AC-RMC-02 | Reject or surface duplicate party/contact/site and supplier candidates, validate approved grade/unit and inactive master, mask bank fields in list/detail/search and CSV. [Master write store][masters] · [Read store][masterread] |
| AC-RMC-03 | Test manual entry, pasted intake, candidate correction, capture-time timezone resolution, missing fields and repeat submission. Confirm dedup creates one authorized enquiry. [Enquiry store][crm] · [Guidance][guided] |
| AC-RMC-04 | Turn parser off or supply ambiguous/untrusted content. Manual entry continues. Confirm content is escaped, no policy change is inferred and no event posts finance. [CRM UI][crm-ui] |
| AC-RMC-05 | Revise and accept quote, check buyer credit and frozen sales rates. Approve a different supplier rate and alternate plant before final commitment. [Quotations][quote] · [Orders][order] · [PO][po] |
| AC-RMC-06 | Allocate 50 m³ across suppliers/plants, multiple loads and competing requests. Verify total capacity and typed direct-site trace, with zero warehouse stock entries. [PO lines][po] · [Dispatch][dispatch] |
| AC-RMC-07 | With 40 m³ verified and 10 pending, validate replay, plant reference mismatch, retained evidence and separate supplier/customer eligibility. [Dispatch][dispatch] · [Supplier match][supmatch] · [Buyer eligibility][eligible] |
| AC-RMC-08 | Reject or return 2 m³. Independently calculate buyer and supplier eligibility, resolve a dispute or correction and preserve original evidence and history. [Quality][quality] · [Reconciliation][recon] · [Invoice][invoice] |
| AC-RMC-09 | Retry and race the same challan, invoice reservation and supplier document. Confirm one canonical event/bill and correct release after the permitted reversal. [Eligibility][eligible] · [Invoice writer][invoice] · [Supplier posting][supbill] |
| AC-RMC-10 | Match plant bill, record advance, two part payments, unapplied amount and duplicate reference, then authorized reversal. Trace to AP, M12 voucher and bank verification. Assert no transfer initiation. [M07 routes][procapi] · [Payment entities][payment] · [M12][posting] |
| AC-RMC-11 | Post a bill, record advance/verified part receipt and try an unverified screenshot and duplicate. Reverse/credit under approval. Prove the unverified submission leaves outstanding unchanged. [AR writer][receipts] · [Balancing projection][ar] |
| AC-RMC-12 | Reconcile §8 numbers, missing costs, positive and negative cash, multi-order/unallocated allocations and duplicate expense counted once. Verify protected values at restricted scope. [Profit][profit] · [Voucher engine][posting] · [Order overview][overview] |
| AC-RMC-13 | Match due dates, promises and dispute/opt-out/payment suppression. Assert manual share audit indicates link activity and never reports external delivery on that evidence. [Promises][promises] · [Reports][reports] · [Quote sharing][quote] |
| AC-RMC-14 | Compare Order 360, briefing, predefined queries and CSV on same tenant, branch, date and source set. Check masked totals and direct permissions. [Order 360][overview] · [Briefing][briefing] · [Reports][reports] |
| AC-RMC-15 | Replay a rule event, inject failure and restart, pause/resume and let an operator recover. Prove one task/draft, manual operation and zero automatic posting or external sends. [Worker patterns][program] · [Canonical posting][posting] |
| AC-RMC-16 | Provider-off golden journey with zero paid calls, fake adapter cap-denial and opt-in/kill-switch behavior. [Entitlements][entitlement] · [Provider composition][program] |
| AC-RMC-17 | Direct cross-tenant/branch and restricted-role requests, malformed values, malicious pasted content, expired/revoked link, unclean file, unauthenticated route and duplicate event. Inspect data exposure and sensitive logging. [M02][access] · [M18][docs] · [DbContext][db] |
| AC-RMC-18 | Persist records through refresh, logout and server restart. Perform isolated database/document/key restore, measured volume and concurrent transaction runs with agreed targets. [Historical checkpoint][checkpoint] · [M18 runbook][doc-status] |
| AC-RMC-19 | Inventory all relevant routes, links, actions, focus states and save feedback. Capture desktop/mobile screenshots and validate meaningful names, keyboard and reduced-motion/contrast behavior. [App routes][routes] · [Crystal Glass audit][ux] · [Theme][theme] |
| AC-RMC-20 | Trader independently completes representative buy/sell cycle including supplier payment before builder collection. Record IDs and reconciled amounts, time/cost metrics, unresolved defects and owner/accountant sign-offs. [Existing UAT context][checkpoint] · [Baseline coverage][coverage] |

### Additional release regressions

- Rerun persisted M01–M19 journeys, including setup invites, tenant role and plan changes, independently scoped users, safe error paths and ordinary owned-fleet and non-RMC orders. Preserve existing customer bill/receipt and stock assumptions. [v2.2 module acceptance][v22] · [Integration inventory][integration] · [Fleet guard][dispatch-vehicles]
- Exercise M07 and M11 partials, advances, TDS, bank charges, invalid ledgers, GST registration and place-of-supply differences, credit/debit notes, approved write-offs, applicable locking/rounding, duplicate reference, safe retry/concurrency and reversal. Reconcile vouchers, ageing and applicable GST reports in a disposable database. [v2.2 §§10.1–10.3][v22] · [Payment model][payment] · [Receipts][receipts] · [Posting][posting] · [GST][gst]
- On previous-head and current-head snapshots, review nullable migration, seed effects, query plans, owner-run verification and guarded rollback refusal with posted data. Verify SQL manual order and environment evidence without production transactions. [v2.4 mandatory regression and release][v24] · [Migration history][migrations] · [M07 SQL runbook][m07-sql]

## Final recommendation

**Approve with Corrections.** The proposed RMC pilot extends the current ERP when the product owner explicitly approves the principal-trader boundary, typed direct-site evidence and transport, and independent supplier/buyer quantities and settlements. Close existing Phase 1A obligations. Gate Phase 1B on the signed OD-RMC decisions, scope and acceptance, and keep live use behind persistent evidence and accountant/trader sign-off. This review used source, offline schema history and current build/test evidence. It added this report only, with no implementation or live database work. [v2.4 §§15–16][v24] · [v2.3 approval record][v23] · [Baseline status][checkpoint]

[v22]: ../requirements/BRD_v2.2.md
[v22d]: ../requirements/Berynx_Construction_360_Master_BRD_v2_2_Complete.docx
[v23]: ../requirements/BRD_v2.3_MVP_Differentiation_Addendum.md
[v23d]: ../requirements/Berynx_Construction360_BRD_v2.3_Differentiation_Addendum.docx
[v24]: ../requirements/Berynx_Construction360_BRD_v2.4_RMC_Pilot_Addendum.docx
[plan]: ../implementation-plan.md
[coverage]: PHASE-1-REQUIREMENT-COVERAGE.md
[integration]: PHASE-1-FRONTEND-BACKEND-INTEGRATION.md
[checkpoint]: PHASE-1-FINALIZATION-CHECKPOINT.md
[diff]: ../modules/P1-V2.3-DIFFERENTIATORS.md
[m07]: ../modules/P1-M07.md
[m07-sql]: ../../database/scripts/P1-M07/README.md
[migrations]: ../../backend/src/Berynx.Infrastructure/Persistence/Migrations/
[snapshot]: ../../backend/src/Berynx.Infrastructure/Persistence/Migrations/BerynxDbContextModelSnapshot.cs
[m07-migration]: ../../backend/src/Berynx.Infrastructure/Persistence/Migrations/20261209080511_P1M07SupplierInvoicePosting.cs
[dispatch]: ../../backend/src/Berynx.Infrastructure/Delivery/EfDeliveryWriteStore.cs
[dispatch-vehicles]: ../../backend/src/Berynx.Infrastructure/Delivery/EfDeliveryWriteStore.cs#L167
[supbill]: ../../backend/src/Berynx.Infrastructure/Procurement/EfSupplierInvoices.cs
[supmatch]: ../../backend/src/Berynx.Infrastructure/Procurement/EfSupplierInvoices.cs#L317
[payment]: ../../backend/src/Berynx.Infrastructure/Persistence/Configurations/Procurement/SupplierPaymentConfiguration.cs
[receipts]: ../../backend/src/Berynx.Infrastructure/Receivables/EfReceivablesWriteStore.cs
[profit]: ../../backend/src/Berynx.Infrastructure/SalesOrders/EfOrderProfitCosts.cs
[posting]: ../../backend/src/Berynx.Infrastructure/Persistence/M12PostingEngine.cs
[provision]: ../../backend/src/Berynx.Api/Onboarding/PlatformTenantEndpoints.cs
[setup]: ../../backend/src/Berynx.Api/Onboarding/TenantSetupEndpoints.cs
[setup-fields]: ../../frontend/src/app/features/onboarding/setup-fields.ts
[entitlement]: ../../backend/src/Berynx.Api/Onboarding/TenantEntitlementService.cs
[access]: ../../backend/src/Berynx.Api/IdentityAccess/M02AccessService.cs
[masters]: ../../backend/src/Berynx.Infrastructure/Masters/EfMastersWriteStore.PartiesSitesContacts.cs
[masterread]: ../../backend/src/Berynx.Infrastructure/Masters/EfMastersReadStore.cs
[crm]: ../../backend/src/Berynx.Infrastructure/Crm/EfCrmWriteStore.cs
[guided]: ../../frontend/src/app/shared/ui/guided-workflow.component.ts
[crm-ui]: ../../frontend/src/app/features/crm/m04.page.ts
[routes]: ../../frontend/src/app/app.routes.ts
[quote]: ../../backend/src/Berynx.Infrastructure/Quotations/EfQuotationsWriteStore.cs
[order]: ../../backend/src/Berynx.Infrastructure/SalesOrders/EfSalesOrderWriteStore.cs
[po]: ../../backend/src/Berynx.Infrastructure/Procurement/EfProcurementWriteStore.cs
[trip]: ../../backend/src/Berynx.Domain/Delivery/Trip.cs
[eligible]: ../../backend/src/Berynx.Infrastructure/Invoicing/BillableChallansQuery.cs
[docs]: ../../backend/src/Berynx.Infrastructure/Documents/M18DocumentService.cs
[recon]: ../../backend/src/Berynx.Infrastructure/SalesOrders/EfOrderDeliveryReconciliation.cs
[quality]: ../../backend/src/Berynx.Infrastructure/Quality/EfQualityWriteStore.cs
[overview]: ../../backend/src/Berynx.Infrastructure/SalesOrders/EfOrderOverviewReadStore.cs
[procapi]: ../../backend/src/Berynx.Api/Procurement/ProcurementModuleEndpoints.cs
[invoice]: ../../backend/src/Berynx.Infrastructure/Invoicing/EfInvoiceWriteStore.cs
[ar]: ../../backend/src/Berynx.Infrastructure/Receivables/EfReceivablesReadStore.cs#L47
[promises]: ../../backend/src/Berynx.Api/Receivables/CollectionPromiseEndpoints.cs
[reports]: ../../backend/src/Berynx.Infrastructure/Reports/EfReportsReadStore.cs
[rates]: ../../backend/src/Berynx.Infrastructure/Procurement/PurchaseCostEvidence.cs
[expense]: ../../backend/src/Berynx.Infrastructure/Expenses/EfExpensesWriteStore.cs
[briefing]: ../../backend/src/Berynx.Infrastructure/Dashboard/EfOwnerBriefing.cs
[overview-ui]: ../../frontend/src/app/features/sales-orders/order-overview.component.ts
[promotion]: ../../backend/src/Berynx.Infrastructure/Promotion/EfPromotionWriteStore.cs
[program]: ../../backend/src/Berynx.Api/Program.cs
[worker]: ../../backend/src/Berynx.Api/IdentityAccess/M02InvitationDeliveryService.cs
[doc-contract]: ../../backend/src/Berynx.Application/Documents/M18Contracts.cs
[db]: ../../backend/src/Berynx.Infrastructure/Persistence/BerynxDbContext.cs
[doc-status]: ../modules/P1-M18.md
[theme]: ../../frontend/src/styles.scss
[ux]: PHASE-1-CRYSTAL-GLASS-UI.md
[challan]: ../../backend/src/Berynx.Infrastructure/DeliveryChallans/EfChallanSyncService.cs
[gst]: ../../backend/src/Berynx.Infrastructure/Gst/EfGstReadStore.cs#L80
