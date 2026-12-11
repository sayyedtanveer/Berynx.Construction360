START TRANSACTION;
SET LOCAL search_path = public, pg_catalog, pg_temp;
SET LOCAL lock_timeout = '10s';
LOCK TABLE public."__EFMigrationsHistory" IN EXCLUSIVE MODE;
DO $guard$
BEGIN
    IF current_database() <> 'berynx_construction_dev' AND right(current_database(), 5) <> '_test' THEN
        RAISE EXCEPTION 'Unexpected database';
    END IF;
    IF (SELECT max("MigrationId" COLLATE "C") FROM public."__EFMigrationsHistory") IS DISTINCT FROM '20261208081223_P1M11M17M18M19SchemaAlignment' THEN
        RAISE EXCEPTION 'Expected migration head 20261208081223_P1M11M17M18M19SchemaAlignment';
    END IF;
END $guard$;
ALTER TABLE m02_permission_catalog DROP CONSTRAINT IF EXISTS "m02_permission_catalog_Action_check";
ALTER TABLE m02_permission_catalog ADD CONSTRAINT "m02_permission_catalog_Action_check"
    CHECK ("Action" IN ('view','create','edit','approve','cancel','export','print','view_cost','deactivate','import','override')
        OR ("PermissionCode" = "Module" || '.' || "Action" AND "Action" ~ '^[a-z0-9_]+([.][a-z0-9_]+)+$'));
INSERT INTO m02_permission_catalog ("PermissionCode","Module","Action","Description") VALUES
    ('m11.receipts.reconcile','m11','receipts.reconcile','Reconcile posted bank receipts in assigned branches'),
    ('m11.receipts.writeoff','m11','receipts.writeoff','Request and post approved customer write-offs in assigned branches'),
    ('m18.import.view','m18','import.view','View tenant import batches'),
    ('m18.import.manage','m18','import.manage','Manage tenant import batches')
ON CONFLICT ("PermissionCode") DO NOTHING;

ALTER TABLE m11_receipt ADD "WriteOffApprovalId" uuid;

ALTER TABLE m11_receipt ADD "WriteOffInvoiceId" uuid;

ALTER TABLE m11_receipt ADD "WriteOffVoucherId" uuid;

CREATE INDEX "IX_m11_receipt_TenantId_WriteOffApprovalId" ON m11_receipt ("TenantId", "WriteOffApprovalId");

CREATE INDEX "IX_m11_receipt_TenantId_WriteOffInvoiceId" ON m11_receipt ("TenantId", "WriteOffInvoiceId");

CREATE INDEX "IX_m11_receipt_TenantId_WriteOffVoucherId" ON m11_receipt ("TenantId", "WriteOffVoucherId");

ALTER TABLE m11_receipt ADD CONSTRAINT "FK_m11_receipt_m02_approval_request_TenantId_WriteOffApprovalId" FOREIGN KEY ("TenantId", "WriteOffApprovalId") REFERENCES m02_approval_request ("TenantId", "RequestId") ON DELETE RESTRICT;

ALTER TABLE m11_receipt ADD CONSTRAINT "FK_m11_receipt_m10_invoice_TenantId_WriteOffInvoiceId" FOREIGN KEY ("TenantId", "WriteOffInvoiceId") REFERENCES m10_invoice ("TenantId", "InvoiceId") ON DELETE RESTRICT;

ALTER TABLE m11_receipt ADD CONSTRAINT "FK_m11_receipt_m12_voucher_TenantId_WriteOffVoucherId" FOREIGN KEY ("TenantId", "WriteOffVoucherId") REFERENCES m12_voucher ("TenantId", "VoucherId") ON DELETE RESTRICT;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261208083500_P1M11ApprovedWriteOffAndPermissions', '10.0.15');

COMMIT;
