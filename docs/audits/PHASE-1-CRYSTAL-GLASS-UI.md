# Phase 1 Crystal Glass screen review

## Plain workspace finish · 10 December 2026

The signed-in shell paints the entire central workspace with a soft ivory-to-champagne gradient and inset edge illumination. It uses existing Carbon & Copper colors and adds no images or workspace backdrop filter. Central material tokens cover shared cards, panels, controls, tabs, table regions, drawers and feedback. Dense panels and inputs use opaque surfaces. The existing sidebar, typography, breakpoints, semantic colors, focus outlines and reduced-motion behavior are retained.

Chrome 158 reviewed the production Angular bundle before and after at 1440×900, 1280×800, 768×1024 and 390×844. Each bundle passed 20 screen and viewport combinations with no runtime exceptions, page-width overflow or route-heading focus failures. The test exercised the licence panel, enquiry filters and drawer, and GST register with isolated HTTP fixtures. The captures do not establish persisted UAT. The existing color tokens give representative contrast ratios of 11.31:1 for body text, 5.60:1 for secondary text, 3.44:1 for input borders and 5.97:1 for focus outlines.

| Screen | Desktop before / after | Mobile before / after |
| --- | --- | --- |
| Operations dashboard | [Before](assets/crystal-glass/plain-workspace/before-dashboard-1440.png) / [After](assets/crystal-glass/plain-workspace/after-dashboard-1440.png) | [Before](assets/crystal-glass/plain-workspace/before-dashboard-390.png) / [After](assets/crystal-glass/plain-workspace/after-dashboard-390.png) |
| Platform tenants | [Before](assets/crystal-glass/plain-workspace/before-administration-1440.png) / [After](assets/crystal-glass/plain-workspace/after-administration-1440.png) | [Before](assets/crystal-glass/plain-workspace/before-administration-390.png) / [After](assets/crystal-glass/plain-workspace/after-administration-390.png) |
| Customer masters | [Before](assets/crystal-glass/plain-workspace/before-master-data-1440.png) / [After](assets/crystal-glass/plain-workspace/after-master-data-1440.png) | [Before](assets/crystal-glass/plain-workspace/before-master-data-390.png) / [After](assets/crystal-glass/plain-workspace/after-master-data-390.png) |
| Enquiry table | [Before](assets/crystal-glass/plain-workspace/before-enquiries-1440.png) / [After](assets/crystal-glass/plain-workspace/after-enquiries-1440.png) | [Before](assets/crystal-glass/plain-workspace/before-enquiries-390.png) / [After](assets/crystal-glass/plain-workspace/after-enquiries-390.png) |
| Enquiry drawer | [Before](assets/crystal-glass/plain-workspace/before-enquiry-drawer-1440.png) / [After](assets/crystal-glass/plain-workspace/after-enquiry-drawer-1440.png) | [Before](assets/crystal-glass/plain-workspace/before-enquiry-drawer-390.png) / [After](assets/crystal-glass/plain-workspace/after-enquiry-drawer-390.png) |
| GST workspace | [Before](assets/crystal-glass/plain-workspace/before-financial-report-1440.png) / [After](assets/crystal-glass/plain-workspace/after-financial-report-1440.png) | [Before](assets/crystal-glass/plain-workspace/before-financial-report-390.png) / [After](assets/crystal-glass/plain-workspace/after-financial-report-390.png) |

The Angular production build passed with the same four component stylesheet budget warnings as the baseline. All 132 tests passed. The compressed global stylesheet increased from 4.38 kB to 4.62 kB. No database migration or deployment SQL is required. [Before browser results](assets/crystal-glass/plain-workspace/before-checks.json) · [After browser results](assets/crystal-glass/plain-workspace/after-checks.json)

## Approval and receivables source links

Chrome 158 verified six exact Order 360 record destinations and the in-order delivery schedule at 1440×900 and 390×844. Each exact record issued one request. Scoped-out fixtures showed the unavailable state, and missing view grants blocked their destinations before a record request. The cancelled credit note showed its status and reason. A schedule link selected one schedule and allowed the user to show the other schedules in the authorized order. The fixture uses synthetic HTTP data. [Desktop source links](assets/phase-1-execution/phase1-financial-source-links-fixture-1440.png) · [Mobile receipt](assets/phase-1-execution/phase1-receipt-link-fixture-390.png) · [Mobile cancelled note](assets/phase-1-execution/phase1-note-link-fixture-390.png) · [Fixture results](assets/phase-1-execution/phase1-financial-source-links-fixture-checks.json)

An additional fixture at the same widths exercised the scoped customer statement, GST register export selection and error handling, and report invoice links and export criteria. [Mobile customer statement](assets/phase-1-execution/phase1-customer-statement-fixture-390.png) · [Desktop GST register](assets/phase-1-execution/phase1-booked-purchase-tax-fixture-1440.png) · [Report fixture results](assets/phase-1-execution/phase1-financial-reports-fixture-checks.json)

## Supplier statement and save feedback · 10 December 2026

Chrome 158 exercised the production Angular bundle at 1440×900 and 390×844 with synthetic API responses. The checks cover branch-scoped supplier choices, retry without a stale toast, duplicate-request prevention, period and ageing amounts, movement pagination, reversal display, CSV download and oversized export, keyboard dismissal and focus return, and statement access scoped to the supplier-payment grant. Each mobile movement shows both amounts together. [Desktop](assets/phase-1-execution/supplier-statement-fixture-1440.png) · [Mobile](assets/phase-1-execution/supplier-statement-fixture-390.png) · [Mobile ageing](assets/phase-1-execution/supplier-statement-ageing-fixture-390.png) · [Fixture assertions](assets/phase-1-execution/supplier-statement-fixture-checks.json)

Order 360 browser fixtures cover exact M07 goods receipt, M12 accounting voucher and M19 dispute activity navigation, along with the related reversal, scoped denial and error recovery. A single router outlet prevents recreation of routed pages when the workspace chrome appears. [Source links](assets/phase-1-execution/order-360-source-links-fixture-1440.png) · [Mobile receipt](assets/phase-1-execution/order-360-goods-receipt-fixture-390.png) · [Mobile dispute activity](assets/phase-1-execution/order-360-dispute-activity-fixture-390.png) · [Fixture assertions](assets/phase-1-execution/order-360-exact-links-fixture-checks.json)

Roles preserve clone and delete confirmations while the register reloads. Licence retry preserves the recorded save confirmation and clears the refresh alert without sending another update. The production bundle reports five existing component stylesheet warnings. The onboarding and role styles are smaller, and the static cascade comparison covered 44 properties at 390, 600, 799 and 1440 pixels.

The final Chrome bundle passed 20 sidebar transitions and 20 direct entries at 320, 390, 1024 and 1440 pixels. Company setup, branches and plants, platform tenants, dispatch and delivery challans each focused their matching heading and selected their own navigation item. Roles and permissions retained business names, mobile picker and aligned checkboxes without page-width overflow. [Desktop](assets/phase-1-execution/roles-navigation-fixture-1440.png) · [Mobile](assets/phase-1-execution/roles-navigation-fixture-390.png) · [Fixture assertions](assets/phase-1-execution/roles-navigation-fixture-checks.json)

## Supplier payment browser verification · 10 December 2026

Chromium exercised the actual payment workspace with synthetic API responses at desktop and mobile widths. The test entered the branch, supplier and transfer reference, previewed a ₹1,500 fixture payment with ₹30 withholding and ₹1,470 net, and verified the confirmation requirement before the Post action became available. No bank or payment provider was contacted. [Desktop](assets/supplier-settlement/payment-withholding-1440.png) · [Mobile](assets/supplier-settlement/payment-withholding-390.png) · [Fixture results](assets/supplier-settlement/checks.json)

## Current screen verification · 10 December 2026

Checked the production Angular bundle in Chromium at 1440×900 and 390×844 with isolated API fixtures. Verified the licence history failure state, focus restoration, primary link text color, payables filtering and source link, mobile bill rows and the GST reversal display. The primary CTA now retains the inverse text color over the copper surface. The licence panel reuses the shared tab styles and meets the existing component budget. Five other component stylesheet warnings remain. The screenshots are fixture evidence. Persistent browser UAT is pending.

| Screen | Desktop | Mobile |
| --- | --- | --- |
| Platform tenants · History | [Licence history at 1440 px](assets/phase-1-execution/licence-history-1440.png) | [Licence history at 390 px](assets/phase-1-execution/licence-history-390.png) |
| Procurement · Supplier payables | [Supplier payables at 1440 px](assets/phase-1-execution/supplier-payables-1440.png) | [Supplier payables at 390 px](assets/phase-1-execution/supplier-payables-390.png) |
| GST workspace · Supplier bill postings | [Booked purchase tax at 1440 px](assets/phase-1-execution/booked-purchase-tax-1440.png) | [Booked purchase tax at 390 px](assets/phase-1-execution/booked-purchase-tax-390.png) |

Prior Crystal Glass baselines and initial interaction captures remain in the earlier review below. [Current browser check results](assets/phase-1-execution/checks.json)

Revision date 2026-12-09. Reviewed against the Phase 1 requirements in [BRD v2.2](../requirements/BRD_v2.2.md) and the [approved v2.3 differentiator scope](../requirements/BRD_v2.3_MVP_Differentiation_Addendum.md). The review covers the current Angular routes and overlays. Each browser capture uses the running Angular application with isolated HTTP responses, empty transaction registers and an empty dashboard period. No PostgreSQL connection or SQL execution was made.

## Design system

| Part | Implementation |
| --- | --- |
| Palette and surfaces | `frontend/src/styles.scss` defines carbon, copper, pearl, semantic colours, opacity, reflections and elevation. The toolbar uses one backdrop filter with an opaque fallback. Data tables and forms use opaque surfaces. |
| Type and density | Inter variable with system fallbacks. 28px page headings, 18px sections, 16px panels, 30px desktop metrics, 13–14px controls and 12px helper text. The base height is 42px, table rows are 46px, and the narrow layout targets 44px for primary touch controls. |
| Layout | `_breakpoints.scss` supplies compact, navigation and wide breakpoints. `_patterns.scss` covers actions, tabs, numeric alignment, file inputs, status chips and table regions. `_workrooms.scss` shares page, panel, filter, grouped field and transaction drawer layout. |
| Shell | Navigation is grouped by business task and filtered by the existing effective module and permission response. Platform links also require the platform session flag. The active group expands on navigation. The toolbar shows company and the scope returned by the API. Mobile navigation closes on link, Escape, or the close button and restores focus. Public quotation links use a standalone layout. |
| Reusable controls | Button, input, form field, card, status chip, data table, empty and loading states, vector icon, searchable select and native modal directive. The searchable select filters the options supplied by the current master endpoint. Existing API IDs and server validation are retained. |
| Provisioning and licensing | Create tenant has a connected three-step indicator, grouped company and first-admin fields, a searchable and filterable catalogue, persistent selected module summary and review. The same catalogue is used for subscription assignment and plan inclusion editing. Server responses supply module code, display name, description, order, active state and core status. The frontend navigation catalogue supplies category and icon, plus existing route and permission mappings. Core and plan inclusion rules remain enforced server-side. |

### Accessibility and responsive checks

- Chrome computed-style checks checked Inter loading, headings, example control dimensions and document width. Desktop, laptop, tablet and phone layouts were checked. Long tables scroll inside their own keyboard-focusable region.
- The tested solid-colour token pairs reached contrast ratios of 12.78:1 for body text on pearl, 5.60:1 for secondary text on the canvas, 5.52:1 for white on the lightest primary copper stop, 5.20:1 for white on the lightest active navigation stop, 6.75:1 for the workspace focus border and 3.44:1 for the control border. These are representative token checks. A complete WCAG AA audit and assistive-technology review across populated workflow states remain pending.
- Standard tabs use real links or buttons with current or pressed states. The wizard announces its current step and moves focus to the new section. Native transaction dialogs provide keyboard focus management and Escape dismissal. The create-in-context drawer retains its existing nested keyboard handling.
- Remaining limitations include reference-ID fields where existing flows expect an ID, browser-native date controls, browser-native action confirmations in some workflows, and local search constrained to loaded records. Native browser rendering provides file input and date picker behaviour.

### Browser evidence

- [Desktop before and after](assets/crystal-glass/desktop-before-after.jpg)
- [Phone layouts and focus](assets/crystal-glass/phone-review.jpg)
- [Navigation hover, active selection and toolbar panels](assets/crystal-glass/toolbar-interactions.jpg)
- [Transaction editors](assets/crystal-glass/transaction-editors.jpg)
- [Route checks and computed styles](../../frontend/.angular/crystal-review/evidence/after-browser-checks.json)
- [Transaction editor checks](../../frontend/.angular/crystal-review/evidence/after-dialogs-browser-checks.json)

The browser logs and individual PNGs are in the ignored `frontend/.angular/crystal-review/evidence` workspace directory. Chrome exercised 60 distinct paths, including 130 route and viewport combinations and 14 additional editor states. No document-width overflow or JavaScript runtime errors were detected in the final run. Wizard checks confirmed entries and selected add-ons survive Back. Quotation checks confirmed the native dialog opens and responds to Escape at all five benchmark sizes. The mobile shell check confirmed Escape closes navigation and returns focus.

## Screen register

**Evidence convention.** Every in-scope route below has a before/after desktop and/or phone capture in the workspace browser evidence directory. The benchmark dashboard, Create tenant, quotation and sign-in views were also captured at 1920×1080, 1440×900, 1280×800, 768×1024 and 390×844. Route names used in the evidence index replace slashes with hyphens. The table records screen-specific placement and remaining workflow coverage. `Shell`, `Panel`, `Tabs`, `Drawer`, and `Grid` refer to the reusable patterns above. Each authenticated route was exercised with a controlled session in Chrome. Live authorization, persisted records, posting, data scope, provider delivery and full populated-state acceptance remain pending.

### Workspace, access and provisioning

| Screen and route | Role and objective | Prior issue and control placement | Pattern and remaining checks |
| --- | --- | --- | --- |
| Workspace dashboard `/` | Signed-in staff or platform admin opens the right work area | Replaced the single loose entry point with a role-driven operations entry and platform tenant/plan actions adjacent to their purpose. | Shell, responsive destination panels. Live session and role variants pending. |
| Sign-in `/login` | User enters email and password | Split brand from the task. Email precedes password, show/hide sits inside the password field, and the submit precedes account recovery and activation. | Collapses to compact brand strip. Keyboard focus and font checked. Auth against live identity pending. |
| Invitation `/login?view=activate` | Invited user activates membership | Link entry is separated from credentials when a secure link is already present. Submit is adjacent to the verification fields. | Sign-in family. Owner invitation link and provider delivery pending. |
| Password recovery `/login?view=forgot` | User requests a reset and chooses a new password | Email-only first step. Reset-link verification, new password and return to sign-in sit together in their respective states. | Request form captured. Reset response and secure token acceptance pending. |
| Login challenges `/login` after password | User completes workspace selection, TOTP setup, verification or recovery | Each state uses one work area with its own heading and primary action; read-only provisioning material stays near its confirmation code. | Shared sign-in form. Challenge states are implemented in the route and require live sign-ins for browser acceptance. |
| Platform tenants `/setup/platform` | Platform admin finds a company or begins provisioning | Replaced repeated tenant cards with a scannable tenant table. Create tenant sits in the heading; licence detail and audit open through the row. | Table region, pagination. Empty state reviewed; real tenant rows and lifecycle actions pending. |
| Create tenant `/setup/create` | Platform admin provisions company and administrator | Company and email pair first, then base plan, catalogue and selections, then a review. Back and Continue are aligned with sticky desktop actions. | Stepper, catalogue, and fieldset. Chrome exercised step changes and retained form data. Create and invitation delivery pending. |
| Plans and catalogue `/setup/plans` | Platform admin defines plans and quota terms | Plan terms appear above searchable module selection. Existing plan entries show business names, and editing reuses the same picker. | Grid and catalogue. CRUD and licence propagation pending. |
| Onboarding `/setup/wizard` | Tenant admin resumes setup | Progress remains above the ordered, linked setup sequence. Tenant export stays adjacent to setup navigation. | Shared form patterns. Progress and resume from persisted state pending. |
| Setup entry `/setup/home` | Platform admin, tenant admin, or accountant enters the appropriate setup destination | The existing role-based redirect leads to platform tenants, onboarding, or opening balances. | No standalone view; destination evidence is listed above and below. |
| Company profile `/setup/company` | Tenant admin records company identifiers and settings | Uses labelled registered company fields, consistent inputs and a bounded workspace. | Grid. Long and invalid legal identifiers need live-state review. |
| Registrations, branches and plants `/setup/locations` | Tenant admin establishes sites and registrations | Keeps registrations, branches and plants in their existing dependency order, with repeatable rows in labelled sections. | Grid. Populated branching and registration validation pending. |
| Financial year and numbering `/setup/numbering` | Tenant admin configures series | Fiscal settings come before per-document series and their existing previews. | Grid. Validation and sample sequences pending. |
| Bank, UPI and cash accounts `/setup/accounts` | Tenant admin prepares payment accounts | Repeated account entries stay in their own sections, with save below the collection. | Grid. Masked and assigned-bank states pending. |
| Tax defaults and units `/setup/taxes` | Tenant admin configures reusable tax and units | Grouped defaults and unit rows with adjacent short numeric/code controls. | Grid. Tenant-specific rates and units pending. |
| Invite users `/setup/invites` | Tenant admin stages invitations | Invite details precede the form action. | Grid. Secure activation and quota enforcement pending. |
| Opening balances `/setup/openings` | Accountant or tenant admin prepares opening entries | Import file guidance precedes the entry grid and balance feedback. | Grouped forms and native file control. Workbook validation and locked-after-live states pending. |
| Go-live checklist `/setup/checklist` | Tenant admin resolves prerequisites | Each requirement links to the position where it can be fixed. Go-live remains gated by the existing readiness rule. | Linked checklist. Populated checks and go-live action pending. |
| Plan and usage `/setup/usage` | Tenant admin monitors usage | Usage, quota and its warning remain grouped by resource. | Panels. Metering boundary states pending. |
| MFA `/m02/mfa` | Tenant user enrolls or replaces authenticator | Provisioning material appears before verification; recovery codes stay in a distinct section. | Narrow form. Valid/invalid code and recovery handling pending. |
| Security policy `/m02/security` | User-access administrator sets MFA policy | Policy toggles are labelled by affected role and save is below them. | Narrow panel, native checkboxes. Live enforcement pending. |
| Users `/m02/users` | User-access administrator invites and manages membership | Identity and role/data scope are separate areas, with the user register and reassignment work in separate panels. | Responsive form and scrollable register. Deactivation and reassignment acceptance pending. |
| Roles `/m02/roles` | Role administrator assigns permissions | Role list drives a permission detail panel. Groups collapse to a single column on narrow screens. | Split panels and checkboxes. Populated permission matrix pending. |
| Approval rules `/m02/approval-rules` | Rules administrator configures routing | Rule list precedes predicates and approval levels. Matching conditions are grouped together. | Split panels and grouped form. Rule overlap and role assignment tests remain live-state pending. |
| My approvals `/m02/approvals` | Approver reviews work and delegates | Inbox, decision handling and delegation maintain separate sections. | Panels. Request history and approvals require persisted records. |
| Profile and sessions `/m02/profile` | Signed-in user reviews profile and revokes sessions | Profile details, notifications and sessions remain grouped by action. | Panels with scrollable session table. Populated session and keyboard feedback pending. |
| Audit log `/m02/audit` | Auditor researches events | Filters appear immediately above the register. The table scrolls within its boundary. | Responsive filters and table. Populated event details pending. |

### Master data and linked records

| Screen and route | Role and objective | Prior issue and control placement | Pattern and remaining checks |
| --- | --- | --- | --- |
| Customers `/m03/customers` | Masters operator maintains customer identity and terms | Replaced the long master navigation strip with related screens. Company/billing, tax/registration and terms/credit have separate fieldsets. | Tabs and grid. Populated edit/deactivation pending. |
| Customer sites `/m03/sites` | Masters operator relates sites to a customer | Customer reference precedes site and address; address and site access notes use wider fields. | Related tabs and grid. Live create-in-context pending. |
| Contacts `/m03/contacts` | Masters operator maintains contact and consent details | Customer relation precedes contact details and contact preferences. | Related tabs and grid. Data states and consent validation pending. |
| Suppliers `/m03/suppliers` | Procurement master operator maintains commercial supplier data | Tax IDs and registration separated from company identity, billing address and commercial terms. | Related tabs and grid. Populated edit pending. |
| Supplier plants `/m03/plants` | Procurement master operator relates plants to supplier | Source supplier precedes plant identity and plant details. | Related tabs and grid. Linked supplier/plant records pending. |
| Products `/m03/products` | Catalogue operator records product, unit and HSN | Code, description and category appear before unit and category attributes. | Grid and native inputs. Product-specific validation pending. |
| Price lists `/m03/price-lists` | Pricing operator maintains terms and validity | List header retains adjacent paths to price lines and RMC rates. | Related tabs and grid. Effective dates and linked records pending. |
| Price lines `/m03/price-lines` | Pricing operator maintains product rates | Price list selector precedes product and rate inputs. Load list rates stays beside the edit actions. | Related tabs and grid. Approved price snapshots pending. |
| RMC rate cards `/m03/rmc-rate-cards` | Pricing operator configures grade and service rates | Product, grade, slump, admixture and pump selectors stay with rate basis and validity. | Related tabs and grid. Real matching criteria pending. |
| Vehicles `/m03/vehicles` | Fleet operator maintains vehicles and validity | Vehicle identity and type precede the supporting document and expiry fields. | Related tabs and grid. Expiry and restriction states pending. |
| Drivers `/m03/drivers` | Fleet operator maintains driver contact and licence | Contact fields appear with identity before licence and validity options. | Related tabs and grid. Licence state coverage pending. |
| Pumps and equipment `/m03/equipment` | Fleet operator maintains equipment | Equipment type and identifiers precede capacity and operational fields. | Related tabs and grid. Populated records pending. |
| Tax and HSN `/m03/tax` | Tax operator maintains HSN and checks effective rates | Rate resolution stays separate from the master editor. Date and GST identity inputs sit with the resolution action. | Related tabs and grid. Approved rate lookup pending. |
| GST overrides `/m03/category-tax-overrides` | Tax operator manages category overrides | Classification and customer entity fields precede dates, rate and reason. | Related tabs and grid. Effective-date conflicts pending. |
| Units `/m03/units` | Master operator defines unit codes | Short code and precision fields use a labelled grid. Conversions sit in the related navigation. | Related tabs and grid. Existing unit relationships pending. |
| Unit conversions `/m03/unit-conversions` | Master operator defines scale factors | Source and target units precede the numeric conversion factor. | Related tabs and grid. Conversion use in transactions pending. |
| Payment terms `/m03/payment-terms` | Accounts master operator sets payment timing | Name and terms precede numeric day inputs and save. | Related tabs and grid. Due-date and edit validation pending. |
| Charge types `/m03/charge-types` | Billing master operator defines charge treatment | Type and tax treatment fields are grouped near the description. | Related tabs and grid. Quotation and billing handoff pending. |
| Bank and cash accounts `/m03/bank-accounts` | Accounts master operator reviews configured ledgers | Account register remains the focus; related configuration tabs provide context. | Related tabs and register. Real ledger bindings pending. |
| Customer 360 `/m03/customer-360` | Sales or accounts staff opens a customer overview | Customer selection precedes panels and linked-record subsections. Related master navigation remains compact. | Grid and existing record selection buttons. Populated permissions, balances and links pending. |
| Supplier bank accounts `/m03/supplier-bank-accounts` | Authorized accounts staff maintains beneficiary accounts | Supplier selection, masked accounts, edit form and audit history remain intentionally separate. | Panels and register. Protected create/edit, redaction and audit pending. |
| Fleet compliance `/m03/fleet-compliance` | Fleet operator reviews current document eligibility | Warnings and eligibility table precede contextual checks and internal notifications. | Related tabs and table. Expiry rows and published notification evidence pending. |

### Sales, operations, finance and control

| Screen and route | Role and objective | Prior issue and control placement | Pattern and remaining checks |
| --- | --- | --- | --- |
| Enquiries `/m04/enquiries` | Sales operator qualifies enquiries and follows up | List, stages and follow-up views sit above the search toolbar; capture and details retain contextual master entry. | Tabs and table. Nested drawer populated state and board drag behaviour require applicable UAT. |
| Quotations `/m05/quotations` | Sales operator prepares and issues quotes | Search/status above the register. Editor separates party, products, compact quantity and discount controls, charges, pricing and terms. Save remains in reach. Detail groups amounts and audit history. | Table, searchable select and native drawer. Draft opens and Escape checked. Live price resolution and issuance pending. |
| Public quotation `/public/quotes/:token` | Customer reviews the quote and responds | Standalone document page shows amount alignment and a separately labelled response area. | Table region and forms. Expired link appearance reviewed. Valid link and real provider OTP pending. |
| Sales orders `/m06/orders` | Sales operator creates or converts and tracks fulfilment | Moved source selection to tabs. Customer and order terms are grouped above products and quantities. Order details retain fulfilment, amendments and history. | Table and drawer. Persisted conversion, approvals and schedule outcomes pending. |
| Procurement `/m07/procurement` | Buyer issues POs and records receipts | Supplier and delivery references precede product lines. The quantity/rate pair and the goods receipt editor stay in transaction context. | Table and drawer. Commercial snapshots and receipt posting pending. |
| Dispatch `/m08/dispatch` | Dispatcher or supervisor schedules delivery and reviews evidence | Date controls beside heading. Evidence review, unscheduled deliveries and scheduled pours each have distinct actions. Trip, upload and review panels are titled dialogs. | Work queues and drawer. Populated trips, uploads, scanner status and actual evidence actions pending. |
| Delivery challans `/m09/challans` | Operations or accounts staff verifies proof and unbilled ageing | Status filters precede date and customer filters. Quantity and value align, details separate snapshot fields, history and corrections. | Tabs, table and detail drawer. Populated challans and document output pending. |
| Sales invoices `/m10/invoices` | Accounts operator selects eligible challans and reviews an invoice | Selection is a labelled checklist. Invoice details and charge overrides are grouped below it with persistent selection count and draft action. | Tabs, table and drawer. Draft, post and reversal require live delivery and ledger facts. |
| Receipts and collections `/m11/receipts` | Accounts or collections staff records and allocates payment | Receipts, notes and statement workspaces are grouped into tabs. Capture groups customer, branch, date and payment above the posted-invoice allocation area. | Tabs, table and drawer. Cheque, allocation, refunds, write-off and statement tie-out pending. |
| Accounting `/m12/accounting` | Accountant reviews books and creates authorized vouchers | Books and controls use tabs. Journal header details are separate from ledger lines, with debit and credit totals by the posting action. | Tabs and drawer. Financial statement, locked period and posting validations pending. |
| GST `/m13/gst` | Tax operator reviews readiness and exports internal data | Period controls sit in the header. Register, source totals, checks and supplier/HSN information keep their existing distinct areas. | Panels with numeric rows. Filing validation and data tie-out pending. |
| Expenses `/m14/expenses` | Accounts staff records a cost or manages approval | Expense and payment is the primary group. Category setup and optional supplier, tax and linked records fold into labelled disclosure sections. | Panels and fieldsets. Tenant config, approval, posting and attachments pending. |
| Operations dashboard `/m15/dashboard` | Operations or management reviews period health | Compact KPI grid, work queues and trip status distribution. Dates sit beside the heading. Links to work queues depend on current permissions and entitlement. | Material cards and source-backed meter. Empty period reviewed. Populated chart, totals and permission variants pending. |
| Reports `/m16/reports` | Manager or analyst runs a report | Report and period are visible first. Secondary scope filters are in an expandable section. Export stays next to Run and requires results. | Filters and table. Populated reports and export audit pending. |
| Promotion `/m17/promotion` | Catalogue and consent manager maintains publishable product data | Catalogue and consent workspaces use consistent navigation and field grouping, with editor and record table boundaries. | Tabs, editor and table. Live publishing, consent actions and public marketing workflow pending. |
| Documents and cross-cutting `M18` | Staff work with attachments, audit and tenant export | No standalone M18 workspace is registered. Existing audit, import, export, notifications and evidence integrations are reviewed in their host routes. | Host routes above. Full cross-cutting design coverage depends on absent or incomplete interfaces. |
| Quality and disputes `/m19/quality` | Quality operator registers samples and reviews disputes | Sample, criteria and disputes switch through named tabs. Test and evidence actions remain linked to the relevant sample or dispute. | Tabs and panels. Populated sample, criteria and dispute resolution pending. |

### Approved v2.3 differentiators

| Interface | Current implementation evidence |
| --- | --- |
| Profit Leakage Control | No dedicated interface. The operations dashboard retains the API’s data coverage messages. |
| One-Click Order 360 | No dedicated cross-module interface. Existing order details and the fulfilment tracker are included in the sales-order review. |
| Owner Daily Briefing | No dedicated briefing interface. Existing workspace and operations dashboards are included in the review. |
| Dispute-Proof Delivery Reconciliation | No dedicated end-to-end reconciliation interface. Existing dispatch evidence and quality disputes are reviewed in their host screens. |
| WhatsApp Manual Share / Link-First | No dedicated WhatsApp interface. Existing secure quotation link presentation is styled. |
| Guided Simple Mode | No role-level mode switch or guided operational interface. The tenant provisioning wizard is an existing onboarding workflow. |

## Functional regression

Transaction writes share Crystal Glass progress, completion and error feedback. Native transaction drawers show feedback inside the topmost open drawer. Identical in-flight JSON writes share a single transport response. Action handlers with per-click request IDs also guard repeat submissions. Tenant plan assignment treats redundant writes as no changes and preserves the existing audit history. Existing subscription status changes use the Lifecycle controls and report the resulting state separately from a follow-up refresh failure.

Platform tenants opens a focused licence panel with subscription status, plan and term dates in the summary. Overview groups quota usage, administrator invitations and module access. Plan changes, lifecycle actions and history have separate views. Closing the panel restores focus to the tenant's licence button. The existing platform APIs and authorization apply to every action.

The Roles and permissions editor uses business names and catalogue descriptions for grants, with aligned checkboxes, a permission search and a compact role selector on phones. Existing create, edit and cancel grants govern the controls. Company setup and Branches and plants open their tenant setup pages directly. Unit conversions opens its existing master-data screen. Routed workspace pages focus their headings on arrival, and query-only changes retain the current focus.

Chrome fixtures covered populated roles and route focus at 320, 390, 1024 and 1440 pixels, including a dual-role tenant and platform administrator. Company profile, branch setup, platform tenants, dispatch and delivery challans each showed the matching sidebar selection and focused page heading. The fixture checks found no page-width overflow or browser exceptions.

- The application code continues to use existing guards, server authorization, tenant isolation and branch restrictions. The presentation catalogue confers no permissions.
- Schema and SQL impact is none. No migration, apply script or rollback is required for these frontend changes.
- `npm.cmd --prefix frontend run build` passed. Initial production bundle size was 380.76 kB raw and 100.93 kB estimated transfer. Component style warnings remain for onboarding, identity/access, enquiries, sales orders and quality.
- `npm.cmd --prefix frontend test` passed 97 tests across 29 files, including retention of the selected customer when filtering a long catalogue.
- `dotnet build backend/Berynx.Construction360.slnx -c Release --no-restore -p:BaseOutputPath=bin/CrystalReview/` passed with zero warnings and errors. The isolated output avoids existing DLLs held by the running server.
- `dotnet test backend/tests/Berynx.UnitTests/Berynx.UnitTests.csproj -c Release --no-build --no-restore -p:BaseOutputPath=bin/CrystalReview/` passed all 197 unit tests.
- `git diff --check` passed. A static scan found no unresolved CSS custom property references.
- Database-dependent integration is **PENDING**. For owner-run database integration tests, configure `BERYNX_TEST_POSTGRES` with the connection string for a disposable localhost PostgreSQL database whose name ends in `_test`. Use the repository’s existing environment instructions and keep credentials out of source and this register.

## Personal UAT

For personal UAT, open [the normal local sign-in](http://localhost:4200/login) with the owner-managed API configuration. If the frontend is stopped, run `npm.cmd --prefix frontend start` from the project root. Use your normal provisioned accounts. Begin with a platform admin and confirm tenant creation fields survive Back, plan-included modules can be distinguished from selected add-ons, and the tenant and licence screens show real data. Then use a scoped tenant account and confirm plan/RBAC visibility, try the mobile navigation and keyboard order, and review a real quotation, delivery, invoice, receipt and report through the existing workflows. Include populated tables, least-privilege accounts, and use of screen-reader and high-contrast settings. Final visual acceptance, production approval and provider-backed verification remain with the owner.
