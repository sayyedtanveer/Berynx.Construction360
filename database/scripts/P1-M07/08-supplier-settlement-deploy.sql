START TRANSACTION;
SET LOCAL search_path = public, pg_catalog, pg_temp;
SET LOCAL lock_timeout = '10s';
SET LOCAL berynx.m02_seed = 'on';
LOCK TABLE public."__EFMigrationsHistory" IN EXCLUSIVE MODE;
DO $guard$
BEGIN
    IF current_database() <> 'berynx_construction_dev' AND right(current_database(), 5) <> '_test' THEN
        RAISE EXCEPTION 'Unexpected database';
    END IF;
    IF (SELECT max("MigrationId" COLLATE "C") FROM public."__EFMigrationsHistory")
        IS DISTINCT FROM '20261209080511_P1M07SupplierInvoicePosting' THEN
        RAISE EXCEPTION 'Unexpected EF migration head';
    END IF;
END $guard$;

DROP INDEX "IX_m07_supplier_payment_allocation_TenantId_SupplierPaymentId_~";
DROP INDEX "IX_m07_supplier_payment_TenantId_Number";
ALTER TABLE m07_supplier_payment
    ADD "BranchId" uuid,
    ADD "RecordedByUserId" uuid,
    ADD "ReferenceKey" character varying(100),
    ADD "ReversalJournalId" uuid,
    ADD "SubmissionFingerprint" character varying(64),
    ADD "WithholdingSnapshotJson" jsonb;

CREATE INDEX "IX_m07_supplier_payment_allocation_TenantId_SupplierPaymentId_~"
    ON m07_supplier_payment_allocation ("TenantId", "SupplierPaymentId", "SupplierInvoiceId");
CREATE UNIQUE INDEX "IX_m07_supplier_payment_TenantId_BranchId_Number"
    ON m07_supplier_payment ("TenantId", "BranchId", "Number") WHERE "BranchId" IS NOT NULL;
CREATE UNIQUE INDEX "IX_m07_supplier_payment_TenantId_BranchId_PaymentMode_Referenc~"
    ON m07_supplier_payment ("TenantId", "BranchId", "PaymentMode", "ReferenceKey")
    WHERE "ReferenceKey" IS NOT NULL AND "Status" = 'Posted';
CREATE UNIQUE INDEX "IX_m07_supplier_payment_TenantId_Number"
    ON m07_supplier_payment ("TenantId", "Number") WHERE "BranchId" IS NULL;

INSERT INTO m02_permission_catalog ("PermissionCode", "Module", "Action", "Description") VALUES
    ('m07.supplier_payments.view', 'm07', 'supplier_payments.view', 'View scoped supplier payments and advances'),
    ('m07.supplier_payments.post', 'm07', 'supplier_payments.post', 'Record verified supplier payments and apply advances'),
    ('m07.supplier_payments.reverse', 'm07', 'supplier_payments.reverse', 'Reverse posted supplier payments and restore allocations'),
    ('m07.supplier_payments.configure', 'm07', 'supplier_payments.configure', 'Record authorized tenant supplier withholding rules')
ON CONFLICT ("PermissionCode") DO NOTHING;

INSERT INTO m02_system_role_template ("RoleKey", "Name", "Description") VALUES
    ('SupplierPaymentPoster', 'Supplier payment poster', 'Record and view supplier payments in assigned branches'),
    ('SupplierPaymentController', 'Supplier payment controller', 'Review and reverse supplier payments in assigned branches'),
    ('SupplierWithholdingAccountant', 'Supplier withholding accountant', 'Manage accountant-authorized withholding rules with tenant-wide scope')
ON CONFLICT ("RoleKey") DO NOTHING;

INSERT INTO m02_system_role_permission ("RoleKey", "PermissionCode") VALUES
    ('SupplierPaymentPoster', 'm07.purchase_orders.view'),
    ('SupplierPaymentPoster', 'm07.supplier_payments.view'),
    ('SupplierPaymentPoster', 'm07.supplier_payments.post'),
    ('SupplierPaymentPoster', 'global.view_cost'),
    ('SupplierPaymentController', 'm07.purchase_orders.view'),
    ('SupplierPaymentController', 'm07.supplier_payments.view'),
    ('SupplierPaymentController', 'm07.supplier_payments.reverse'),
    ('SupplierPaymentController', 'global.view_cost'),
    ('SupplierWithholdingAccountant', 'm07.purchase_orders.view'),
    ('SupplierWithholdingAccountant', 'm07.supplier_payments.configure')
ON CONFLICT DO NOTHING;

SELECT m02_seed_tenant("TenantId") FROM onboarding_tenant ORDER BY "TenantId";

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261210111409_P1M07SupplierSettlement', '10.0.15');
COMMIT;
