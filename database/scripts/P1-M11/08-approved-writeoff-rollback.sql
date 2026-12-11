START TRANSACTION;
SET LOCAL search_path = public, pg_catalog, pg_temp;
SET LOCAL lock_timeout = '10s';
LOCK TABLE public."__EFMigrationsHistory" IN EXCLUSIVE MODE;
DO $guard$
BEGIN
    IF current_database() <> 'berynx_construction_dev' AND right(current_database(), 5) <> '_test' THEN
        RAISE EXCEPTION 'Unexpected database';
    END IF;
    IF (SELECT max("MigrationId" COLLATE "C") FROM public."__EFMigrationsHistory") IS DISTINCT FROM '20261208083500_P1M11ApprovedWriteOffAndPermissions' THEN
        RAISE EXCEPTION 'Expected migration head 20261208083500_P1M11ApprovedWriteOffAndPermissions';
    END IF;
END $guard$;
LOCK TABLE m11_receipt IN ACCESS EXCLUSIVE MODE;
DO $guard$
BEGIN
    IF EXISTS (SELECT FROM m11_receipt WHERE "WriteOffVoucherId" IS NOT NULL
        OR "WriteOffApprovalId" IS NOT NULL OR "WriteOffInvoiceId" IS NOT NULL) THEN
        RAISE EXCEPTION 'Rollback refused: approved write-off references exist';
    END IF;
END $guard$;

ALTER TABLE m11_receipt DROP CONSTRAINT "FK_m11_receipt_m02_approval_request_TenantId_WriteOffApprovalId";

ALTER TABLE m11_receipt DROP CONSTRAINT "FK_m11_receipt_m10_invoice_TenantId_WriteOffInvoiceId";

ALTER TABLE m11_receipt DROP CONSTRAINT "FK_m11_receipt_m12_voucher_TenantId_WriteOffVoucherId";

DROP INDEX "IX_m11_receipt_TenantId_WriteOffApprovalId";

DROP INDEX "IX_m11_receipt_TenantId_WriteOffInvoiceId";

DROP INDEX "IX_m11_receipt_TenantId_WriteOffVoucherId";

ALTER TABLE m11_receipt DROP COLUMN "WriteOffApprovalId";

ALTER TABLE m11_receipt DROP COLUMN "WriteOffInvoiceId";

ALTER TABLE m11_receipt DROP COLUMN "WriteOffVoucherId";

DELETE FROM "__EFMigrationsHistory"
WHERE "MigrationId" = '20261208083500_P1M11ApprovedWriteOffAndPermissions';

COMMIT;
