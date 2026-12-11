# Berynx Construction 360 — Project Instructions

## Source of truth
- Read `docs/requirements/BRD_v2.2.md` before proposing or implementing any project module.
- v2.2 completion and conflict-resolution sections take priority over any conflicting v2.1 material retained within the file. Do not silently invent new business policies; document design decisions in `docs/decisions.md`.
- The BRD describes requirements; do not assume a capability is implemented because it is specified.
- Implement only the explicitly requested phase/module; do not pre-create unused features, routes, menus, tables or APIs.

## Execution modes

- **Module Mode (default).** Complete the assigned module or the requested change within it using the permanent module workflow. Report its evidence and stop at the assigned boundary.
- **Phase Mode (explicit authorization only).** Confirm approved scope and read the [central requirement register](docs/audits/PHASE-1-REQUIREMENT-COVERAGE.md), [active phase progress report](docs/progress/PHASE-1-CHECKPOINT.md) and [current verification and UAT checkpoint](docs/audits/PHASE-1-FINALIZATION-CHECKPOINT.md). Execute remaining approved requirements in dependency order. Apply the permanent workflow and retain evidence for each module. Continue to the next approved module without another prompt. Record blocked items and continue independent authorized work. Stop when the assigned phase ends or all remaining work is gated by approvals or genuine blockers. Phase authorization does not extend to unapproved requirements, database deployment, production operations, Git finalization or future phases. Require actual evidence for database-dependent acceptance.
- **Review Mode.** Use read-only analysis for architecture, requirements, security, release readiness and planning. Application edits require a separate implementation assignment.

## Initial workspace
- Parent folder: `Berynx.Construction360` (the already-open Zed project root).
- Backend is an independent .NET solution under `backend/`.
- Frontend is an independent Angular workspace under `frontend/` (no .NET solution is needed for Angular).
- Shared documentation stays at root under `docs/`; initial reference documents are read-only unless the user requests changes.
- Do not create a GitHub repository, add/replace a remote, or commit, merge or push. The user performs database deployment and Git finalization.
- Do not modify files outside this project root.

## Permanent user-approved module workflow — Phases 1–5

Apply these steps to each assigned module. Follow the selected execution mode for when to stop. Missing live database access or uncommitted earlier modules does not block implementation. Database deployment follows ADR-009 and Git finalization remains owner-controlled.

1. Read the applicable BRD sections, existing module documentation, decisions, dependencies and current code. Implement only the assigned module.
2. Implement the module end-to-end across domain/business rules, backend/API and Angular UI, reusing existing contracts and services.
3. Generate EF Core migrations and review model diffs for unintended changes, data loss and migration drift.
4. Generate and review PostgreSQL deployment SQL for new tables, alterations, indexes, constraints, required seeds and verification. Generate separate guarded rollback SQL. Follow the database boundaries below.
5. Run available .NET Release builds, NUnit unit tests, Angular production build/tests, applicable static checks and `git diff --check`. Fix confirmed non-database defects and rerun affected checks.
6. Verify signed-in flows through the approved application and the existing non-production database where authorized. Track ordinary persisted UAT separately from integration fixtures. If a disposable database is unavailable, mark the isolated fixture cases **PENDING** and continue independent ordinary development and UAT.
7. Update module documentation with acceptance coverage, migrations, exact SQL paths and manual execution order, tests and all limitations/dependencies.
8. Review security, tenant isolation, secrets, generated artifacts and unrelated changes; preserve all pre-existing work.
9. Report the module evidence. Stop in Module Mode. In authorized Phase Mode, continue within the approved phase as specified above.

### Database and Git boundaries

- Synchronize existing databases additively across all phases. Review generated SQL for destructive DDL/DML, type changes, constraints and data-loss risks. Preserve records and historical transactions through backward-compatible changes. Treat any destructive exception or rollback as a separate owner-approved operation.

- The owner authorizes local application connectivity, strictly read-only schema and migration inspection, and normal non-production application testing on `127.0.0.1:5432/berynx_construction_dev` using the existing approved settings, tenants and UAT records. Use the normal application UI/API for UAT data changes and record evidence. Use a read-only transaction for direct inspection. Production or another persistent database requires separate authorization.
- Preserve existing tenants, records, permissions, and financial history. Do not create a replacement database, drop, truncate or reset existing data, manually write application rows, or use the development database for destructive fixtures. Add needed UAT records through approved application workflows. Keep secrets in approved local configuration.
- Prepare and review PostgreSQL deployment, verification and guarded rollback SQL under ADR-009. Confirm a recoverable backup and obtain explicit owner authorization for the exact reviewed migration and target before executing deployment SQL on the owner's behalf. Read-only access and application UAT do not authorize deployment. Startup must not execute `Database.Migrate`, `EnsureCreated` or DDL. Do not use `dotnet ef database update`.
- Schema-managing integration tests require an existing, explicitly authorized disposable loopback PostgreSQL database ending in `_test`. Reuse it when available. Creating a database requires separate permission. Record those cases as pending when this setup is unavailable, independently of ordinary application verification.
- Keep credentials out of agent definitions, chat, source, documentation and test output. Use approved secret storage for authorized test configuration.
- Do not automatically commit, merge or push. The user owns Git finalization and manual SQL execution. Never discard unrelated changes or include secrets/build outputs.
- Provider integration and pilot/UAT evidence are reported separately. Do not claim provider-backed delivery or production approval unless actually verified.

## Platform baseline
- Backend: ASP.NET Core Web API / C#, PostgreSQL / EF Core, JWT-based authentication, modular monolith, DDD boundaries and CQRS where useful.
- Frontend: Angular / TypeScript, responsive and accessible UI, installable PWA at the appropriate phase.
- Follow clean dependencies: Domain independent; Application -> Domain; Infrastructure -> Domain/Application; API as composition root.
- Use supported, compatible SDK and CLI versions, record exact versions in the README. Prefer .NET 10 LTS if the machine supports it.
- Tests required for implemented functionality; do not claim tests/build passed without actually running them.

## Small-business usability — Phases 2–5

- Let one authorized Company Admin complete ordinary entitled work within assigned permissions and branch scope. Explain mandatory independent approvals and how to route them to separately authorized approvers.
- Support contextual master creation through existing authorized workflows. Keep unsaved transaction data in place and select the new master on return.
- Design applicable master bulk operations with each module. Reuse the shared template generator, business-reference resolution, validation and preview, authorized import and export, version-bound edits, history, guarded undo and Carbon and Copper Crystal Glass controls. Preserve server-generated and external identifiers, audit changes, reject ambiguous or stale inputs, and keep tenant and branch boundaries in every entry point.
- Reuse the initial setup workbook for supported master dependencies. Retain manual entry and optional staff invitations, and use the dedicated opening-balance workflow for financial opening data.
- Generate applicable business references server-side through shared numbering. Provide configurable defaults for numbering, optional approvals and approved business settings. Audit prospective changes and preserve issued references, pending approvals and mandatory controls.
- Resolve workbook relationships using approved business keys or unambiguous names. Distinguish generated references from external identifiers and semantic codes such as GSTINs and unit codes.
- Reuse the Carbon and Copper Crystal Glass design system. Verify these flows through the signed-in UI, API, and persistent non-production PostgreSQL records under the existing database authorization.

## Mandatory business safeguards
- Use the shared permission catalogue and live tenant entitlements for new modules and screens. Resolve built-in, company-wide Tenant Admin business read access centrally. Keep financial actions and sensitive grants explicit, and reuse the same effective access for UI navigation and API enforcement.
- Every tenant-owned record and query must respect server-enforced tenant isolation; RBAC must be enforced server-side.
- Store money, quantities and rates as decimal/numeric with precision specified in the BRD; never use float for monetary arithmetic.
- Posted financial records are immutable and adjusted only by authorized reversal/correction flows; preserve audit history.
- No hardcoded GSTINs, prices, tax rates, invoice series, company names or approval thresholds.
- Operational transaction, accounting, reporting and dashboard views must derive from a consistent source of truth; avoid duplicated business calculations in Angular.
- Use explicit state transitions, immutable snapshots when necessary, idempotency and concurrency safeguards.

## Working protocol
1. Read applicable requirements and existing code, then summarize scope, files, migration impact, risks and acceptance criteria.
2. Follow the permanent user-approved module workflow above. Do not block implementation on live database access, earlier-module Git finalization, or database-dependent tests.
3. Implement only within the selected, authorized scope and preserve existing/unrelated work.
4. Report commands and results accurately; mark unavailable database tests pending, never passed.
5. Provide SQL paths and the owner's manual execution order. Apply the database and execution-mode boundaries above.
6. Never delete or overwrite existing work without confirming necessity.

## Continuous Execution and Assignment Closure

When the owner authorizes a complete enhancement, module or phase:

- Treat the entire authorized scope as one assignment.
- Use intermediate checkpoints to track progress and record exact continuation points.
- Continue automatically through implementation, build, integration, verification and defect resolution.
- Use specialized agents for independent parallel work under the lead and specialist workflow.
- Reuse existing authorization for approved work.
- Complete all independently executable requirements before reporting external blockers.
- Declare completion only when the applicable acceptance criteria are satisfied.
- Preserve mandatory security, migration and business approval controls.
- Maintain accurate progress documentation throughout execution.

The objective is a complete working implementation with verified acceptance evidence.

## Lead and specialist workflow

- The main Codex chat leads the assignment. Establish the authorized phase, requirements, applicable directory guidance, current implementation and acceptance evidence before delegating. The v2.3 Markdown approval governs the six Phase 1 differentiators in documented order. For v2.4 pilot work, verify the exact recorded approval and remaining decisions in `docs/decisions.md`. Earlier approvals for a specific test or deployment do not authorize later execution.
- Use native project agents from `.codex/agents/` when specialist input materially improves the result. Use the [routing and handover guide](docs/development-agents.md). Keep small fixes local. Parallelize independent reviews and run at most three specialists concurrently. Specialists delegate only with explicit lead authorization and within the active session rules.
- Give each agent a bounded task, approved requirement and phase, unique write paths or read-only mode, dependencies, contract boundaries, acceptance criteria and test responsibilities. Assign one owner each for shared API contracts, EF Core migrations, global styling, implementation of approved financial posting rules, and requirement documentation. Keep finance, security and code review independent of implementation where practical. Serialize overlaps or use an authorized isolated worktree. Preserve existing work.
- The lead resolves conflicting findings against authoritative records, integrates assigned changes, obtains independent review where warranted, and verifies the result. Report actual evidence, unresolved decisions and remaining gates. Sandbox, permission, database, Git and release boundaries still apply.
