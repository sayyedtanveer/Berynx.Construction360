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
        IS DISTINCT FROM '20261208083500_P1M11ApprovedWriteOffAndPermissions' THEN
        RAISE EXCEPTION 'Unexpected EF migration head';
    END IF;
END $guard$;


ALTER TABLE m07_supplier_invoice ADD "RecordedByUserId" uuid;

ALTER TABLE m07_supplier_invoice ADD "SubmissionFingerprint" character varying(64);

ALTER TABLE m06_sales_order ADD "ConfirmedPurchaseCostsJson" jsonb;

ALTER TABLE m05_quotation_line ADD "MaterialCostEstimateJson" jsonb;

INSERT INTO m02_permission_catalog ("PermissionCode", "Module", "Action", "Description") VALUES
    ('m07.supplier_invoices.post', 'm07', 'supplier_invoices.post', 'Match and post purchase-order supplier invoices'),
    ('m07.supplier_invoices.reverse', 'm07', 'supplier_invoices.reverse', 'Reverse posted unpaid supplier invoices')
ON CONFLICT ("PermissionCode") DO NOTHING;

INSERT INTO m02_system_role_template ("RoleKey","Name","Description") VALUES
    ('SupplierInvoicePoster','Supplier invoice poster','Match and post within assigned branches'),
    ('SupplierInvoiceController','Supplier invoice controller','Independently review variances and reverse unpaid invoices')
ON CONFLICT ("RoleKey") DO NOTHING;

INSERT INTO m02_system_role_permission ("RoleKey","PermissionCode") VALUES
    ('SupplierInvoicePoster','m07.purchase_orders.view'),
    ('SupplierInvoicePoster','m07.supplier_invoices.post'),
    ('SupplierInvoicePoster','global.view_cost'),
    ('SupplierInvoicePoster','approvals.create'),
    ('SupplierInvoicePoster','approvals.view'),
    ('SupplierInvoiceController','m07.purchase_orders.view'),
    ('SupplierInvoiceController','m07.supplier_invoices.reverse'),
    ('SupplierInvoiceController','global.view_cost'),
    ('SupplierInvoiceController','approvals.view'),
    ('SupplierInvoiceController','approvals.approve')
ON CONFLICT DO NOTHING;

SELECT m02_seed_tenant("TenantId") FROM onboarding_tenant ORDER BY "TenantId";

WITH seeded_rules AS (
    INSERT INTO m02_approval_rule
        ("TenantId","RuleId","Name","EntityType","AmountGreaterThan","Enabled","Version")
    SELECT r."TenantId",gen_random_uuid(),'Supplier invoice matching variance','M07SupplierInvoice',0,true,1
    FROM m02_role r
    WHERE r."RoleKey" = 'SupplierInvoiceController'
    AND NOT EXISTS (
        SELECT FROM m02_approval_rule a WHERE a."TenantId" = r."TenantId"
            AND a."EntityType" = 'M07SupplierInvoice'
    )
    RETURNING "TenantId","RuleId"
)
INSERT INTO m02_approval_level ("TenantId","RuleId","Level","ApproverRoleId","SlaMinutes")
SELECT s."TenantId",s."RuleId",1,r."RoleId",1440
FROM seeded_rules s
JOIN m02_role r ON r."TenantId" = s."TenantId" AND r."RoleKey" = 'SupplierInvoiceController';

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261209080511_P1M07SupplierInvoicePosting', '10.0.15');

COMMIT;
