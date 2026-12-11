START TRANSACTION;
SET LOCAL search_path = public, pg_catalog, pg_temp;
SET LOCAL lock_timeout = '10s';
LOCK TABLE public."__EFMigrationsHistory" IN EXCLUSIVE MODE;
LOCK TABLE m07_supplier_payment, m07_supplier_payment_allocation, m07_activity IN ACCESS EXCLUSIVE MODE;
DO $guard$
BEGIN
    IF current_database() <> 'berynx_construction_dev' AND right(current_database(), 5) <> '_test' THEN
        RAISE EXCEPTION 'Unexpected database';
    END IF;
    IF (SELECT max("MigrationId" COLLATE "C") FROM public."__EFMigrationsHistory")
        IS DISTINCT FROM '20261210111409_P1M07SupplierSettlement' THEN
        RAISE EXCEPTION 'Unexpected EF migration head';
    END IF;
    IF EXISTS (SELECT FROM m07_supplier_payment WHERE "BranchId" IS NOT NULL OR "RecordedByUserId" IS NOT NULL
                  OR "ReferenceKey" IS NOT NULL OR "ReversalJournalId" IS NOT NULL
                  OR "SubmissionFingerprint" IS NOT NULL OR "WithholdingSnapshotJson" IS NOT NULL)
       OR EXISTS (SELECT FROM m07_activity WHERE "EntityType" IN ('SupplierPayment', 'SupplierWithholding')) THEN
        RAISE EXCEPTION 'Rollback refused: supplier settlement or authorization evidence exists';
    END IF;
END $guard$;

DROP INDEX "IX_m07_supplier_payment_allocation_TenantId_SupplierPaymentId_~";
DROP INDEX "IX_m07_supplier_payment_TenantId_BranchId_Number";
DROP INDEX "IX_m07_supplier_payment_TenantId_BranchId_PaymentMode_Referenc~";
DROP INDEX "IX_m07_supplier_payment_TenantId_Number";
ALTER TABLE m07_supplier_payment DROP "BranchId", DROP "RecordedByUserId", DROP "ReferenceKey",
    DROP "ReversalJournalId", DROP "SubmissionFingerprint", DROP "WithholdingSnapshotJson";
CREATE UNIQUE INDEX "IX_m07_supplier_payment_allocation_TenantId_SupplierPaymentId_~"
    ON m07_supplier_payment_allocation ("TenantId", "SupplierPaymentId", "SupplierInvoiceId");
CREATE UNIQUE INDEX "IX_m07_supplier_payment_TenantId_Number" ON m07_supplier_payment ("TenantId", "Number");

-- Retain role templates and existing grants for manual access review.
DELETE FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261210111409_P1M07SupplierSettlement';
COMMIT;
