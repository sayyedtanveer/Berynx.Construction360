-- Zero rows indicate all expected changes are present.
WITH expected(name, parent, key) AS (VALUES
    ('WriteOffApprovalId','m02_approval_request','RequestId'),
    ('WriteOffInvoiceId','m10_invoice','InvoiceId'),
    ('WriteOffVoucherId','m12_voucher','VoucherId')
)
SELECT name AS discrepancy FROM expected e WHERE
    NOT EXISTS (SELECT FROM information_schema.columns c WHERE c.table_schema='public' AND c.table_name='m11_receipt'
        AND c.column_name=e.name AND c.data_type='uuid' AND c.is_nullable='YES')
    OR NOT EXISTS (SELECT FROM pg_constraint c WHERE c.conrelid='public.m11_receipt'::regclass AND c.contype='f'
        AND c.convalidated AND c.confrelid=to_regclass('public.' || e.parent)
        AND pg_get_constraintdef(c.oid) = format('FOREIGN KEY ("TenantId", %I) REFERENCES %I("TenantId", %I) ON DELETE RESTRICT',e.name,e.parent,e.key))
    OR NOT EXISTS (SELECT FROM pg_indexes i WHERE i.schemaname='public' AND i.tablename='m11_receipt'
        AND i.indexname='IX_m11_receipt_TenantId_' || e.name)
UNION ALL
SELECT code FROM (VALUES ('m11.receipts.reconcile'),('m11.receipts.writeoff'),('m18.import.view'),('m18.import.manage')) e(code)
WHERE NOT EXISTS (SELECT FROM public.m02_permission_catalog WHERE "PermissionCode"=code)
UNION ALL SELECT 'migration history' WHERE NOT EXISTS (SELECT FROM public."__EFMigrationsHistory"
    WHERE "MigrationId"='20261208083500_P1M11ApprovedWriteOffAndPermissions');
