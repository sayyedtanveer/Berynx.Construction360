# Berynx development agents

The main Codex chat coordinates repository work. [AGENTS.md](../AGENTS.md) is the project instruction source, and the specialist files narrow each assignment. The framework supports planning across all five phases. The lead checks current authorization before assigning implementation.

## Existing configuration inventory

| Source | Observed responsibility and trigger | Disposition |
| --- | --- | --- |
| [Root AGENTS.md](../AGENTS.md) | Applies from the active checkout. Defines BRD precedence, repository structure, module gates, verification, data isolation and owner-managed SQL and Git. | Retained in full. Added delegation and integration rules. |
| Project agent and instruction discovery | The active checkout had no .codex/config.toml, .codex/agents definitions, nested AGENTS.md or AGENTS.override.md, project skills, rules, hooks, automations or MCP configuration files. A separate checkout under .delta has its own root instructions. | Added native agents to the active checkout. Separate checkout instructions retain their own scope. |
| Codex built-ins | default supplies general assistance, worker handles general implementation, and explorer performs read-heavy investigation. Their generic responsibilities overlap parts of engineering and review. | Retained. Select a named specialist when a Berynx subject or decision boundary matters. The main session handles generic coordination. |
| User-level Codex configuration | The user profile marks this checkout trusted and has existing model, desktop, Windows, notification and plugin settings plus a Node REPL MCP entry. The user rules file contains eight existing allow rules. No user guidance override, personal custom agents, agent override settings or standalone hooks file was found. | Inspected metadata and rule categories read-only. Retained the profile, sign-in and permissions. |
| Project documentation and source | BRD approvals, ADRs, module contracts, architecture, testing, SQL governance and implementation evidence determine the answer for each assignment. | Reused by reference. The framework adds specialist ownership and review triggers. |

The configuration assignment adds neither an application module nor a parallel instruction hierarchy. The role catalogue fills fifteen uncovered project responsibilities. Design and implementation, defense and corrective work, and evidence collection and release judgment remain separate assignments.

## Requirements and decision precedence

- Use the [v2.2 Markdown master](requirements/BRD_v2.2.md) and [v2.2 Word reference](requirements/Berynx_Construction_360_Master_BRD_v2_2_Complete.docx). Apply the v2.2 completion and conflict-resolution sections to the retained v2.1 material.
- The product-owner record approves DIF-P1-01 through DIF-P1-06 in the implementation plan’s sequence. The v2.3 Word copy has proposed status. DIF-P2 through DIF-P5 are approved for planning. [Markdown approval](requirements/BRD_v2.3_MVP_Differentiation_Addendum.md#product-owner-approval-record) · [Word copy](requirements/Berynx_Construction360_BRD_v2.3_Differentiation_Addendum.docx) · [Implementation order](implementation-plan.md#approved-implementation-order)
- Treat the original v2.4 RMC addendum as a proposal. The v2.4.1 record approves continuing implementation and end-to-end testing for the corrected direct-supply scope, including supplier commitment, direct-site acknowledgement and independently verified buyer evidence. Check each other pilot decision for its own approval. Commercial terms, real financial configuration, live cutover and owner acceptance retain their recorded gates. The compatibility review is analysis and the finalization audit is dated evidence. [v2.4 proposal](requirements/Berynx_Construction360_BRD_v2.4_RMC_Pilot_Addendum.docx) · [Compatibility review](audits/BRD-V2.4-COMPATIBILITY-REVIEW.md) · [Operating decisions](decisions.md#v241-scope-and-operating-decisions) · [Current checkpoint](audits/PHASE-1-FINALIZATION-CHECKPOINT.md)
- Review actual source, relevant [module records](modules/), [requirement coverage](audits/PHASE-1-REQUIREMENT-COVERAGE.md) and [frontend/backend integration](audits/PHASE-1-FRONTEND-BACKEND-INTEGRATION.md). A requirement, source implementation, executed test, owner UAT, pilot acceptance and release authorization each need their own evidence.
- Follow the current Angular 22 standalone app and .NET 10 modular monolith, PostgreSQL and EF Core, approved authentication and tenant authorization, common posting engine and Crystal Glass system. The architecture overview carries proposed guidance. Selected and approved ADRs, actual dependencies and the BRD determine implementation constraints. [Architecture](architecture/overview.md) · [ADR register](decisions.md) · [Backend](../backend/README.md) · [Frontend](../frontend/README.md) · [Crystal Glass](audits/PHASE-1-CRYSTAL-GLASS-UI.md)

## Agent catalogue

Each listed role is new. The existing root lead and instructions were extended, and the built-ins and user-level configuration were kept.

| Native role | Select for | Working mode and handover |
| --- | --- | --- |
| [erp_architect](../.codex/agents/erp_architect.toml) | Modular boundaries, dependencies, shared contracts and cross-phase design | Read-only architecture options, ADR recommendation and acceptance checks |
| [business_analyst](../.codex/agents/business_analyst.toml) | Requirement IDs, approvals, workflow questions and acceptance criteria | Read-only scope, workflow map and open decisions |
| [finance_specialist](../.codex/agents/finance_specialist.toml) | Procure-to-Pay, Order-to-Cash, tax, subledgers and period controls | Read-only source-to-ledger trace, approved cases and financial tests |
| [backend_engineer](../.codex/agents/backend_engineer.toml) | Domain services, application workflows, API, validation and backend fixes | Assigned writes, backend build and test evidence |
| [frontend_engineer](../.codex/agents/frontend_engineer.toml) | Angular routes, state, reusable controls, forms and API contracts | Assigned writes, production build and component evidence |
| [ux_designer](../.codex/agents/ux_designer.toml) | Crystal Glass layout, accessibility and responsive presentation | Read-only rendered evidence and prioritized recommendations |
| [database_engineer](../.codex/agents/database_engineer.toml) | EF model, schema, indexes, numeric precision and rollback | Assigned schema or SQL artifact writes, offline checks and manual run order |
| [security_reviewer](../.codex/agents/security_reviewer.toml) | Defensive identity, tenant, role, entitlement and sensitive-data review | Read-only severity-ranked findings and negative tests |
| [integration_engineer](../.codex/agents/integration_engineer.toml) | Cross-module contracts, external adapters and data lineage | Read-only by default, assigned integration writes and compatibility evidence |
| [qa_engineer](../.codex/agents/qa_engineer.toml) | Requirement coverage and unit, API, PostgreSQL and financial regressions | Assigned tests, exact commands, outcomes and blockers |
| [browser_e2e_tester](../.codex/agents/browser_e2e_tester.toml) | Signed-in journeys, affected controls, network and responsive checks | Authorized non-production scenarios and reproduction evidence |
| [code_reviewer](../.codex/agents/code_reviewer.toml) | Independent correctness, maintainability and regression review | Read-only findings ranked by severity with file and symbol references |
| [automation_engineer](../.codex/agents/automation_engineer.toml) | Deterministic jobs, retries, fallback and provider-neutral adapters | Read-only by default, assigned Phase 1 writes and failure or recovery evidence |
| [documentation_specialist](../.codex/agents/documentation_specialist.toml) | Traceability, module records, ADRs and evidence | Assigned documentation writes with source links and open gates |
| [release_reviewer](../.codex/agents/release_reviewer.toml) | Release prerequisites, operational recovery, rollback and UAT handover | Read-only readiness evidence and a gate-by-gate recommendation |

## Routing

The lead selects specialists based on the requested work, with or without role names in the prompt. Apply [the execution mode in AGENTS.md](../AGENTS.md#execution-modes) before delegating.

- **Module Mode** completes the assigned module and stops at its boundary.
- **Phase Mode** requires an explicit whole-phase assignment. Use the [execution register](audits/PHASE-1-REQUIREMENT-COVERAGE.md#current-execution-register--10-december-2026), current checkpoint and approved dependency order. Record the evidence per module, continue independent approved work through blockers, and stop at the phase boundary or when only gated work remains.
- **Review Mode** permits read-only analysis or planning. Use it for future-phase planning and for the routing exercises below.

Use these defaults in order where there is a dependency.

| Task | Routing |
| --- | --- |
| New business feature | Business analyst, architect if boundaries change, assigned implementation, QA, code review |
| Backend defect | Backend engineer, QA, independent code review where warranted |
| Frontend or visual defect | UX designer when layout needs review, frontend engineer, browser tester |
| Financial change | Finance specialist, backend engineer, database engineer if needed, financial QA, independent reviewer |
| Schema change | Architect if needed, database owner, backend engineer, QA, release reviewer |
| Identity or authorization | Security reviewer, relevant engineers, security and QA verification |
| Cross-module or provider integration | Integration engineer, owning engineers, automation engineer where applicable, end-to-end tester |
| Phase or release gate | Business analyst, QA, security and release review. Lead consolidates the gate evidence. |

Before delegation, the lead supplies the phase, requirement IDs, done condition, read-only or assigned-write scope, permitted files, dependencies, expected contract changes, acceptance criteria and test responsibility. Parallelize independent discovery and separate file ownership. Assign one owner each for API contracts, EF Core migrations, global styles, implementation of approved financial posting rules, and requirement documentation. Keep policy and code reviewers independent of their implementation owners where practical. Serialize overlaps or use authorized isolated worktrees. Collect each handover and release occupied slots before starting another batch. Specialists preserve pre-existing work, coordinate through the lead and escalate permission, policy, overlap and missing evidence. The lead integrates and independently verifies the result.

## Permissions and evidence

- Native specialists inherit the parent session’s sandbox, approvals, provider and MCP access. A read-only role description is a working instruction. Use an actual read-only session for review or smoke tests. Keep credentials, connection values and tokens out of instructions and outputs.
- Preserve owner-managed Git finalization and manual SQL under ADR-009. Prepare reviewed deploy, verification and guarded rollback artifacts. Application startup is DDL-free. Earlier test or deployment-specific permission does not authorize a later run. PostgreSQL integration tests require explicit authorization and a separately configured disposable localhost database ending in `_test`. The fixtures may manage their isolated schemas. Mark unavailable database checks pending. Persistent non-production application acceptance requires separate owner authorization for the specific environment and scenario. Keep direct database inspection and deployment owner-managed. Production operations require separate authorization. [Database governance](../database/README.md) · [Test strategy](testing/strategy.md)
- Protect tenant and resource scope on the server. Use authoritative business services and decimal arithmetic. Preserve posted history and approved reversal rules. Route finance, commercial, provider, privacy and other pending decisions to the recorded owner.
- Keep work within the assigned phase. Phase 1 covers Core ERP, the approved differentiators and separately approved pilot extensions. Phase 2 covers inventory and commercial depth, Phase 3 builder and project ERP, Phase 4 quality and safety, and Phase 5 optional integration and intelligence. Later phases guide compatibility until the owner assigns implementation. [Five-phase plan](implementation-plan.md#phase-delivery-sequence)
- Every handover records the agent and assigned task, requirement IDs and rules consulted, findings and rationale, files inspected and changed, implementation details where assigned, tests with actual status, risks, dependencies, blockers and next action. Review findings include severity and precise references. The lead rejects unsupported completion claims.

## Configuration and use

The repository settings file is [.codex/config.toml](../.codex/config.toml). Standalone definitions under .codex/agents use name, description and developer_instructions. The project caps native spawned threads at three concurrent specialists, leaves model and reasoning selection to the parent, and requires lead authorization for further delegation. Existing user configuration is retained. [Codex native subagents](https://learn.chatgpt.com/docs/agent-configuration/subagents) · [AGENTS.md discovery](https://learn.chatgpt.com/docs/agent-configuration/agents-md)

Open a **new Codex chat** with this repository selected to load the updated project guidance. From the CLI, start a new session in the repository root. For a read-only verification session, run `codex -a never exec --strict-config --ephemeral --sandbox read-only --json "Use erp_architect to identify the repository architecture. Wait for its report. Read only."` from the root and inspect the spawn and completion evidence. In the interactive CLI, use `/subagents` to inspect spawned threads.

Example requests:

- “Trace this requisition through the approved Phase 1 workflow. Use Business Analyst and Finance Specialist for read-only review, then report the acceptance gaps.”
- “Fix the approved dispatch validation defect. Keep backend edits in the delivery module and have QA verify duplicate submission and branch denial.”
- “Review this Angular drawer with UX and Browser E2E. Use the authorized non-production workspace and collect desktop and mobile evidence.”
- “Review the migration and release bundle with Database Engineer and Release Reviewer. Prepare owner-run artifacts under the existing SQL workflow.”

Add a role only when the catalogue cannot cover a recurring responsibility. Give it a unique filename and matching name, a narrow trigger, relevant references, explicit scope, verification and handover. Add it to the routing guide. Validate TOML and source links and use a fresh read-only Codex session to verify native discovery and exercise the role.

## Validation

Validation used the installed Codex CLI 0.174.0-alpha.17 and the read-only native session option.

- All fifteen role TOMLs and the project config parsed. Agent names matched their filenames and were unique. Role files used only the three required string fields. The linked repository sources resolved.
- The installed app server accepted strict configuration and reported a project layer with an effective concurrency cap of three. A fresh prompt inspection loaded both the permanent module workflow and the new lead instructions from the root AGENTS.md.
- Five native batches returned child handovers for all fifteen named roles. The smoke checks exercised interpretation and routing, with no application or database operations.
- A separate fresh native launch selected database_engineer and returned a temporary marker present only in that role’s developer instructions. This confirmed that the project role instructions reached the child without repository reads or provided excerpts. The marker was removed after the check.

| Native batch | Result against the repository |
| --- | --- |
| Architect, Business Analyst, Database Engineer | Described the modular monolith and dependency direction, verified the v2.3 approval boundary and outstanding pilot decisions, and identified ADR-009 and manual SQL. |
| Finance, UX, QA | Identified the M07, M11 and M12 ownership split and the gross allocation rule, Crystal Glass keyboard interaction, and current acceptance and test distinctions. |
| Security, Backend, Frontend | Identified validated tenant context, platform-role restrictions, backend boundaries, Angular 22 and role-aware route verification. |
| Integration, Browser E2E, Code Review | Identified independent supplier and buyer evidence, fixture browser versus persisted API evidence, and open alternate-plant coverage. |
| Automation, Documentation, Release | Identified provider-off controls and approvals, approval traceability, and the distinction between technical evidence, owner UAT and pilot finance readiness. |

The initial Windows CLI child file reads encountered a package-identity error in the managed read-only session. Ephemeral launches that tried to inherit the parent conversation also failed. The successful native smoke tests used fresh child context and repository excerpts verified by the lead. Direct filesystem reads by each named child remain unverified in that CLI environment. To check direct access, open a fresh Codex chat at the repo root and ask a named role to read the applicable project section with the supported local read-only tools.

All 819 pre-existing working-tree paths retained their original Git status and content hashes. The original AGENTS.md text was retained. Git whitespace checks passed. Framework verification used neither application test data nor database connections.

## Final hardening and routing checks

The installed Codex CLI 0.174.0-alpha.17 loaded the original module workflow and the new execution modes from the root AGENTS.md in a fresh prompt inspection. Strict app-server configuration confirmed the trusted project layer and an effective cap of three. All fifteen role definitions parsed, referenced the common project instructions and handover, and resolved their named source paths. The v2.2 master and v2.3 Markdown approval retain their documented precedence. The v2.4.1 operating decisions distinguish the approved direct-supply work from unresolved pilot conditions.

A fresh native lead session completed six read-only routing dry runs. It selected roles from the existing catalogue for each hypothetical assignment. The dry run performed no implementation.

| Hypothetical assignment | Selected mode and route | Boundary checked |
| --- | --- | --- |
| Complete approved M07 supplier settlement | Module Mode. Business Analyst and Finance Specialist confirm approved scope, then Backend and Frontend implement assigned work. Database Engineer owns migration artifacts when needed. QA, Security and Code Review verify. | One owner for posting and shared contracts. Stop at M07. Unresolved finance decisions and deployment stay behind their own approvals. |
| Improve a procurement transaction screen | Module Mode for the requested screen. Frontend Engineer owns the fix, with UX if needed and Browser E2E for verification. | Keep edits within the agreed screen. Assign one owner for shared styles. |
| Investigate cross-tenant authorization | Review Mode. Security leads the scope trace, with Backend and QA supporting source and test analysis. | Read-only findings. A fix needs a separate implementation assignment. |
| Prepare an unspecified schema change | Review Mode for intake. Identify the requirement and module, then involve Architecture and Database. | If later authorized within a module, the Database Engineer owns EF migrations and manual SQL artifacts. |
| Complete the entire approved Phase 1 | Phase Mode. Business Analyst and Architect reconcile scope and dependencies. The lead assigns each approved module, with QA and Release reviewing phase evidence. | Continue independent work around blockers. Preserve v2.3 order, specific v2.4.1 gates, evidence per module and the Phase 1 boundary. |
| Plan a future Phase 3 module | Review Mode. Business Analyst and Architect map the requirements, dependencies and acceptance criteria. | Deliver planning evidence. Phase 3 implementation needs explicit authorization. |

### Independent repository access on Windows

Five fresh read-only CLI sessions selected all fifteen native roles in batches of three, using fresh child context and file paths without repository excerpts. All fifteen selected roles returned a handover. Each reached a direct attempt to read `AGENTS.md` and received `Failed to create unified exec process: registered Core process has no package identity` before PowerShell ran. **Zero of fifteen child file reads were verified.** The BRD, decision records and role-specific sources remained unread by the children in this run. The successful registration and the earlier excerpt-based behavior results remain separate evidence.

The ordinary managed CLI launch reported a package identity but failed to initialize its in-process app server with access denied. The approved launcher could start native sessions, but Windows returned `APPMODEL_ERROR_NO_PACKAGE` (15700) for its CLI process. The managed daemon version check also failed to reach its control socket with Windows error 10050. No sandbox profile, registered-Core setting, global configuration or permissions were changed. Independent access remains pending on a fresh native session whose command worker is admitted with its package identity. [Registered-Core admission check](https://github.com/openai/codex/blob/main/codex-rs/windows-sandbox-rs/src/app_package.rs) · [Upstream Windows diagnosis](https://github.com/openai/codex/issues/60633)

The hardening edits are limited to AGENTS.md and this guide. All fifteen agent TOMLs, the project config and the 835 other pre-existing working-tree entries passed status and content checks. Git whitespace validation passed. The assignment performed zero Berynx database connections and used no ERP operations, deployment or Git finalization.
