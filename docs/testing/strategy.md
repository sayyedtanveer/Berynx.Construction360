# Test Strategy

Master BRD v2.2 contains the acceptance criteria. Test each implemented story and record evidence.

- **Unit:** domain invariants, status machines, decimals/rounding, validation.
- **Application:** authorization, orchestration, approvals, business calculations, idempotency.
- **PostgreSQL integration:** actual EF mappings and migrations, constraints, transactions and tenant filters in an existing, authorized disposable localhost database ending in `_test`. Set `BERYNX_TEST_POSTGRES` only to that target. Keep unavailable fixture cases pending.
- **API:** JWT roles/scopes, contract/error shapes, concurrency and filters.
- **Frontend:** Angular forms, status/error/loading/permission states, responsive accessibility.
- **Persistent end to end:** on the owner-authorized existing `127.0.0.1:5432/berynx_construction_dev`, exercise Angular → API → EF Core → PostgreSQL using named non-production UAT accounts. Cover both standard enquiry → quotation → order → PO/GRN → dispatch → challan → invoice → receipt → accounting/GST/reporting and approved direct supply with independently verified supplier and buyer events. Record references, permissions, ties to source balances, reload, sign-out/sign-in, and restart. Fixture screenshots are a separate evidence category. [UAT runbook](../audits/PHASE-1-FINALIZATION-CHECKPOINT.md#owner-phase-1-uat-runbook)

## Required negative tests
Cross-tenant access, missing cost-view permission, duplicate simultaneous posting, FY-period lock, unauthorized reversals, missing/late offline action retries, conflicting order/stock quantities, inconsistent ledger/dashboard totals.

For each module: list test command, environment, passed/failed/skipped and specific blocker. Never claim verification without execution.
