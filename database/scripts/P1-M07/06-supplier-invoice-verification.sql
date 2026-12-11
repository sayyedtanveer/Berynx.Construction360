-- Read-only checks. Validate four columns, both permissions and the matching rule.
SELECT "MigrationId" FROM "__EFMigrationsHistory"
WHERE "MigrationId" = '20261209080511_P1M07SupplierInvoicePosting';

SELECT table_name, column_name, data_type, is_nullable
FROM information_schema.columns
WHERE table_schema = 'public' AND column_name IN
    ('RecordedByUserId','SubmissionFingerprint','ConfirmedPurchaseCostsJson','MaterialCostEstimateJson')
AND table_name IN ('m05_quotation_line','m06_sales_order','m07_supplier_invoice')
ORDER BY table_name, column_name;

SELECT "RoleKey","PermissionCode" FROM m02_system_role_permission
WHERE "RoleKey" IN ('SupplierInvoicePoster','SupplierInvoiceController')
ORDER BY "RoleKey","PermissionCode";

SELECT a."TenantId",a."Name",a."Enabled",l."Level",r."RoleKey",l."SlaMinutes"
FROM m02_approval_rule a
LEFT JOIN m02_approval_level l USING ("TenantId","RuleId")
LEFT JOIN m02_role r ON r."TenantId" = l."TenantId" AND r."RoleId" = l."ApproverRoleId"
WHERE a."EntityType" = 'M07SupplierInvoice';

-- Expect no rows. Posted invoice totals and M12 purchase vouchers must balance.
SELECT i."TenantId",i."SupplierInvoiceId"
FROM m07_supplier_invoice i
LEFT JOIN m12_voucher v ON v."TenantId" = i."TenantId" AND v."VoucherId" = i."JournalId"
WHERE i."SubmissionFingerprint" IS NOT NULL
  AND i."Status" IN ('Posted','Part-paid','Paid')
  AND (v."VoucherId" IS NULL OR v."SourceModule" <> 'M07'
    OR v."SourceEntityId" IS DISTINCT FROM i."SupplierInvoiceId"
    OR v."TotalDebit" IS DISTINCT FROM i."Total" OR v."TotalCredit" IS DISTINCT FROM i."Total");

-- Expect no rows. Active matched bills must fit the accepted receipt quantity.
SELECT g."TenantId",g."GoodsReceiptLineId",sum(l."Quantity") AS billed_quantity,
       g."ReceivedQuantity" - g."DamagedQuantity" - g."ShortQuantity" AS accepted_quantity
FROM m07_goods_receipt_line g
JOIN m07_supplier_invoice_line l ON l."TenantId" = g."TenantId"
    AND l."GoodsReceiptLineId" = g."GoodsReceiptLineId"
JOIN m07_supplier_invoice i ON i."TenantId" = l."TenantId"
    AND i."SupplierInvoiceId" = l."SupplierInvoiceId"
WHERE i."Status" IN ('Posted','Part-paid','Paid')
GROUP BY g."TenantId",g."GoodsReceiptLineId",g."ReceivedQuantity",g."DamagedQuantity",g."ShortQuantity"
HAVING sum(l."Quantity") > g."ReceivedQuantity" - g."DamagedQuantity" - g."ShortQuantity";

-- Expect no rows. A reversed posted invoice must retain an offsetting source voucher.
SELECT i."TenantId",i."SupplierInvoiceId"
FROM m07_supplier_invoice i
WHERE i."SubmissionFingerprint" IS NOT NULL AND i."Status" = 'Cancelled' AND i."JournalId" IS NOT NULL
AND NOT EXISTS (
    SELECT FROM m12_voucher v
    WHERE v."TenantId" = i."TenantId" AND v."SourceModule" = 'M07'
        AND v."SourceEntityId" = i."SupplierInvoiceId" AND v."ReversalOfVoucherId" = i."JournalId"
);
