START TRANSACTION;
SET LOCAL search_path = public, pg_catalog, pg_temp;
SET LOCAL lock_timeout = '10s';
LOCK TABLE public."__EFMigrationsHistory" IN EXCLUSIVE MODE;
LOCK TABLE m05_quotation_line, m06_sales_order, m07_supplier_invoice IN ACCESS EXCLUSIVE MODE;
DO $guard$
BEGIN
    IF current_database() <> 'berynx_construction_dev' AND right(current_database(), 5) <> '_test' THEN
        RAISE EXCEPTION 'Unexpected database';
    END IF;
    IF (SELECT max("MigrationId" COLLATE "C") FROM public."__EFMigrationsHistory")
        IS DISTINCT FROM '20261209080511_P1M07SupplierInvoicePosting' THEN
        RAISE EXCEPTION 'Unexpected EF migration head';
    END IF;
    IF EXISTS (SELECT FROM m07_supplier_invoice WHERE "SubmissionFingerprint" IS NOT NULL OR "RecordedByUserId" IS NOT NULL)
        OR EXISTS (SELECT FROM m06_sales_order WHERE "ConfirmedPurchaseCostsJson" IS NOT NULL)
        OR EXISTS (SELECT FROM m05_quotation_line WHERE "MaterialCostEstimateJson" IS NOT NULL) THEN
        RAISE EXCEPTION 'Rollback refused: supplier-invoice or cost snapshot evidence exists';
    END IF;
END $guard$;

-- Retain optional roles and approval configuration for a later deployment.
ALTER TABLE m05_quotation_line DROP COLUMN "MaterialCostEstimateJson";
ALTER TABLE m06_sales_order DROP COLUMN "ConfirmedPurchaseCostsJson";
ALTER TABLE m07_supplier_invoice DROP COLUMN "RecordedByUserId", DROP COLUMN "SubmissionFingerprint";
DELETE FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261209080511_P1M07SupplierInvoicePosting';
COMMIT;
