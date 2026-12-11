# M11, M17, M18 and M19 schema alignment

Migration `20261208081223_P1M11M17M18M19SchemaAlignment` follows `20261128141226_P1M10M11FinancialCompletion`. This is one additive schema change. It introduces 19 columns, four tenant-keyed tables and five secondary indexes. Existing receipts acquire a false reconciliation flag. Other new fields on existing rows are nullable. No seed or financial posting is required by this migration.

## Manual deployment order

1. Confirm the server is the intended localhost instance, the target is `berynx_construction_dev` or a disposable database ending in `_test`, and the application tables are in `public`. Take a restorable backup. Record baseline receipt and quality row counts and the financial totals of a known customer. Pause application writes for this comparison.
2. Check the latest row in `public."__EFMigrationsHistory"` ordered by `"MigrationId"` descending. If it already shows this alignment, go straight to verification. If the previous financial migration is missing, reconcile the earlier migration chain first. Its deployment file is [P1-M10 financial completion](../P1-M10/09-m10-m11-financial-completion.sql). Confirm the M17 operational foundation, M18 secure evidence and M19 quality/dispute schemas and the tenant's required permission seeds and entitlements are present. A database with later history needs its own version review.
3. Execute [01-deploy.sql](01-deploy.sql) as one script with stop-on-error enabled. The transaction takes a history lock, verifies the baseline and uses a ten-second lock timeout. A duplicate object, unexpected history or lock timeout aborts the transaction. Resolve the cause before retrying. Keep the commit result.
4. Execute [05-verification.sql](05-verification.sql). Expect the intended database identity and **zero discrepancy rows**. It checks both history entries, 69 columns including type, nullability and defaults, four tenant-composite primary keys and five secondary indexes including template-name uniqueness per tenant. Compare the receipt and quality row counts and customer totals with the baseline before accepting writes.
5. [99-rollback.sql](99-rollback.sql) is a separate recovery action for this migration only. Rehearse on an empty-feature disposable copy before introducing test data. After rollback, verify the previous history head, absence of the four new tables and 19 added columns, and unchanged baseline counts. Reapply the deployment and repeat verification. The rollback locks the affected tables and aborts on later history, populated new tables or non-default values in the new columns. A populated deployment requires a separately reviewed recovery plan.

## Signed-in acceptance evidence

Use synthetic records in a disposable tenant. Record IDs, roles, expected values and observed results without recording account numbers or credentials.

| Flow | What must be verified |
|---|---|
| M11 receipts | Reload an existing receipt. Reconcile an eligible receipt with a bank date and reference, reload it and confirm it leaves the unreconciled list. Exercise an authorized write-off on an eligible test receipt and verify the amount, actor, reason, timestamp and accounting result against the source record. Check an unauthorized role is refused. |
| M17 promotion | Create and approve a test template and create a campaign with test recipients. Reopen the campaign and compare its recipient records and counts. Verify duplicate template names are refused in one tenant and the other tenant cannot read these records. Provider delivery requires separate provider evidence. |
| M18 import batches | Submit a supported import dry run, reload the batch and compare the dry-run flag, status, counts and reported errors with the submitted rows. Verify the target data stayed unchanged. For undo-capable imports, exercise the supported undo flow and verify both the batch status and target records. |
| M19 quality and disputes | Save and reopen a sample with heat, lot, grade and mill certificate references. Verify the correct site/project criterion is selected. Exercise a dispute with claimed and settled amounts and a real linked credit note or replacement challan as applicable. Reopen the dispute and compare its references, amounts and audit history to their source records. |
| M03 supplier and enquiry | Add a supplier bank account, edit metadata, reload, verify masking and authorized audit visibility, then deactivate it. Create a customer, site and product within one enquiry, save and reopen the enquiry, and confirm the selected IDs and the existing draft values persist. |
| Customer 360 and isolation | For one known customer compare posted pre-tax fiscal-year sales, net posted collections, open/overdue balances and recent order, receipt and delivery evidence to source records. Repeat as a restricted user and in a second tenant. Hidden sections and unavailable totals must not expose records or become zero. Customer profit still requires attributable cost of sales. |

### Known application gaps affecting sign-off

The December 8 follow-up added branch checks, approved write-off vouchers and M11/M18 permission seeds. The owner authorized deployment to the local development database. See [M11 deployment and functional verification](../../../docs/modules/P1-M11.md) for current results and remaining business configuration.

Run `dotnet test Berynx.Construction360.slnx -c Release -m:1` from `backend/` with `BERYNX_TEST_POSTGRES` configured locally for the separately disposable localhost database ending in `_test`. Retain results showing the previously skipped PostgreSQL cases actually ran and passed. Record any mismatch as open even when the offline model check passes.

## Offline verification on December 8, 2026

Release build passed with zero warnings and errors. NUnit passed 194 unit and 27 integration tests on the final run, with 24 PostgreSQL tests pending. The first restricted run failed the temporary-filesystem storage test; the complete rerun passed with local test-process permissions. Angular production build passed with component stylesheet budget warnings, and all 90 tests passed across 27 files. EF reported zero pending model changes. Static review matched the forward and reverse DDL, data guards and catalog verification entries. Working and staged Git whitespace checks passed. SQL execution and signed-in acceptance are owner-run.
