-- Guarded rollback for 20261128141226_P1M10M11FinancialCompletion
-- Manual owner execution only; aborts if new tables or columns contain data.

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM m10_invoice_charge LIMIT 1) THEN
        RAISE EXCEPTION 'Rollback aborted: m10_invoice_charge contains data.';
    END IF;
    IF EXISTS (SELECT 1 FROM m11_note LIMIT 1) THEN
        RAISE EXCEPTION 'Rollback aborted: m11_note contains data.';
    END IF;
    IF EXISTS (SELECT 1 FROM m11_note_event LIMIT 1) THEN
        RAISE EXCEPTION 'Rollback aborted: m11_note_event contains data.';
    END IF;
END $$;

DROP TABLE IF EXISTS m11_note_event;
DROP TABLE IF EXISTS m11_note;
DROP TABLE IF EXISTS m10_invoice_charge;

ALTER TABLE m11_receipt
    DROP COLUMN IF EXISTS "AdvanceRefundedAmount",
    DROP COLUMN IF EXISTS "CancellationReason",
    DROP COLUMN IF EXISTS "CancelledAt",
    DROP COLUMN IF EXISTS "ChequeBouncedAt",
    DROP COLUMN IF EXISTS "ChequeClearedAt",
    DROP COLUMN IF EXISTS "ChequeDepositedAt",
    DROP COLUMN IF EXISTS "ChequeStatus";

ALTER TABLE m10_invoice
    DROP COLUMN IF EXISTS "BillingModeSnapshot",
    DROP COLUMN IF EXISTS "ChargesTaxableAmount",
    DROP COLUMN IF EXISTS "IrnCancelReason",
    DROP COLUMN IF EXISTS "IrnCancelledAt",
    DROP COLUMN IF EXISTS "PlaceOfSupplyOverrideReason",
    DROP COLUMN IF EXISTS "TcsOverridden",
    DROP COLUMN IF EXISTS "TcsOverrideReason",
    DROP COLUMN IF EXISTS "TcsPriorFySalesSnapshot";

ALTER TABLE m03_party
    DROP COLUMN IF EXISTS "TcsApplicable",
    DROP COLUMN IF EXISTS "TcsExemptionReference",
    DROP COLUMN IF EXISTS "TcsExemptionValidUntil";

DELETE FROM "__EFMigrationsHistory"
WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion';
