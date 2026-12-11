SELECT current_database() AS database_name,
       (SELECT max("MigrationId" COLLATE "C") FROM public."__EFMigrationsHistory") AS migration_head;

SELECT column_name, data_type, is_nullable
FROM information_schema.columns
WHERE table_schema = 'public' AND table_name = 'm07_supplier_payment'
  AND column_name IN ('BranchId', 'RecordedByUserId', 'ReferenceKey', 'ReversalJournalId',
                      'SubmissionFingerprint', 'WithholdingSnapshotJson')
ORDER BY column_name;

SELECT indexname, indexdef
FROM pg_indexes
WHERE schemaname = 'public'
  AND tablename IN ('m07_supplier_payment', 'm07_supplier_payment_allocation')
  AND indexname LIKE 'IX_m07_supplier_payment%'
ORDER BY indexname;

SELECT "RoleKey", "PermissionCode"
FROM public.m02_system_role_permission
WHERE "RoleKey" IN ('SupplierPaymentPoster', 'SupplierPaymentController', 'SupplierWithholdingAccountant')
ORDER BY "RoleKey", "PermissionCode";

-- An empty result means booked settlement headers tie to their original and reversal vouchers.
SELECT p."TenantId", p."SupplierPaymentId", p."Number"
FROM public.m07_supplier_payment p
LEFT JOIN public.m12_voucher v ON v."TenantId" = p."TenantId" AND v."VoucherId" = p."JournalId"
LEFT JOIN public.m12_voucher r ON r."TenantId" = p."TenantId" AND r."VoucherId" = p."ReversalJournalId"
WHERE p."SubmissionFingerprint" IS NOT NULL
  AND (v."SourceModule" IS DISTINCT FROM 'M07' OR v."VoucherType" IS DISTINCT FROM 'Payment'
       OR v."SourceEntityId" IS DISTINCT FROM p."SupplierPaymentId"
       OR v."BranchId" IS DISTINCT FROM p."BranchId"
       OR v."TotalDebit" IS DISTINCT FROM p."GrossAmount"
       OR p."GrossAmount" IS DISTINCT FROM p."TdsAmount" + p."NetBankAmount"
       OR (p."Status" = 'Reversed' AND (r."ReversalOfVoucherId" IS DISTINCT FROM p."JournalId"
           OR r."SourceEntityId" IS DISTINCT FROM p."SupplierPaymentId")));
