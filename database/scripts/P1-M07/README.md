# P1-M07 manual database deployment

## Supplier offers

Migration `20261211152319_P1M07SupplierOffers` adds the offer table, tenant-aware keys and references, validation constraints and comparison indexes. The package preserves existing business rows and permission grants. Development read-only verification confirmed that the migration and table are already present. The deployment steps apply to a target still at predecessor `20261210114615_P1DirectSupplierReceipt`.

1. Confirm a recoverable backup and obtain owner approval for this migration on the exact target under ADR-009.
2. Apply [11-supplier-offers-deploy.sql](11-supplier-offers-deploy.sql) once. It checks the predecessor and fails closed if the offer table already exists.
3. Run [12-supplier-offers-verification.sql](12-supplier-offers-verification.sql). Expect the exact migration row, 26 columns, the primary key, four foreign keys, two validated checks and seven indexes including the primary key.
4. Verify signed-in offer creation, comparison and purchase-order selection with authorized records.

[13-supplier-offers-rollback.sql](13-supplier-offers-rollback.sql) requires separate review. It refuses if a newer migration, an offer row or offer audit evidence exists. Subsequent read-only verification confirmed the migration row and expected schema on the development target. See the [verification checkpoint](../../../docs/audits/PHASE-1-FINALIZATION-CHECKPOINT.md#supplier-offers-migration-review) for the execution record.

## Supplier settlement upgrade

The settlement package expects the existing supplier-invoice migration through `20261209080511_P1M07SupplierInvoicePosting`. Apply [08-supplier-settlement-deploy.sql](08-supplier-settlement-deploy.sql) once and run [09-supplier-settlement-verification.sql](09-supplier-settlement-verification.sql). The upgrade adds nullable posting evidence, two branch-aware unique indexes, and optional M02 templates. It preserves historical rows and existing assignments. The verification query for voucher discrepancies should return no rows.

1. In M02, assign **Supplier payment poster** and **Supplier payment controller** to the approved users and branches. Use separate accounts where required. Assign **Supplier withholding accountant** with All scope only to the user authorized to record accountant-approved policy. This template includes purchase-order view for entry to the Procurement screen. Confirm M07 and M12 access in the target tenant.
2. In M12, map `Payables`, `ReceiptBank` or `ReceiptCash`, and `TdsPayable` when withholding applies. Use distinct eligible accounts and the effective branch/GSTIN and date. The current workflow reuses the mapped company cash/bank account.
3. In M03, choose each supplier’s confirmed TDS category. In **Procurement → Supplier payments → Withholding rules**, record the category, effective dates and accountant authorization reference. The supported bases are explicit exemption and approved gross basis above a per-payment threshold. Give finite date ranges where policy is due for review. Cumulative thresholds, adjustments and statutory defaults require separate confirmed rules and remain outside this workflow. Nothing in this deployment seeds accountant policy or grants roles to specific users.
4. In **Supplier payments**, verify the actual bank transfer or cash voucher, review the calculation, enter the reference, and post. The gross amount is allocated against invoices or retained as a party advance. Applying an advance updates the bill balance within the same payable account and branch. Reversal uses an offsetting M12 voucher, with original references and allocation evidence preserved.
5. [10-supplier-settlement-rollback.sql](10-supplier-settlement-rollback.sql) is a separately guarded schema rollback. It refuses once payment or authorization evidence exists. It retains permission catalogues and role templates. After posting, correct records through the authorized reversal flow.

The reviewed deployment and verification were executed on the separate local PostgreSQL rehearsal database `berynx_phase1_uat_test` at port `55439`. No SQL from this increment has been run against the shared development database. The automated suite uses a different database, `berynx_phase1_settlement_test`, on the same isolated local instance.

## Supplier invoice prerequisite

The supplier-invoice increment uses EF migration `20261209080511_P1M07SupplierInvoicePosting`. It expects the existing Phase 1 baseline through `20261208083500_P1M11ApprovedWriteOffAndPermissions`, including the optional M07 module catalogue and PO/GRN permissions from [the baseline seed](04-seed.sql).

1. On the authorized database, apply [05-supplier-invoice-deploy.sql](05-supplier-invoice-deploy.sql). It adds four nullable snapshot or submission columns and seeds two optional roles, two permissions and a variance rule for existing tenants without one. The script preserves existing invoice and cost data.
2. Run [06-supplier-invoice-verification.sql](06-supplier-invoice-verification.sql). Verify the migration, four columns, role grants and variance approval. The posted-voucher discrepancy query should return no rows before and after acceptance.
3. Deploy the application. Assign the poster and independent controller to approved users and branches using M02, and confirm M07/M12 module availability for the tenant. Future tenants inherit the role templates and can configure the invoice variance rule in M02.
4. Configure branch/GSTIN ledger mappings in M12 for `Purchases`, `Payables` and any eligible `InputCgst`, `InputSgst` and `InputIgst` components. Use the tenant's actual ledgers and effective dates.
5. Verify a matching bill, a duplicate retry, concurrent consumption of one receipt, a rate exception reviewed by a second user, a locked accounting period, cross-tenant and out-of-scope access, and an unpaid reversal. Check posted, reversed and historical data in Order 360. PostgreSQL verification is **PENDING** and requires `BERYNX_TEST_POSTGRES` pointing to a disposable authorized localhost database ending in `_test` for the test suite.

[07-supplier-invoice-rollback.sql](07-supplier-invoice-rollback.sql) rolls back the columns and migration history only while all new data columns are empty. It retains the optional catalogue configuration. Use financial reversals and retain the database schema after posting or recording cost evidence.
