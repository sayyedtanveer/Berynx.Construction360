BEGIN READ ONLY;
SET LOCAL search_path = public, pg_catalog, pg_temp;
DO $verify$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261210114615_P1DirectSupplierReceipt')
        OR (SELECT count(*) FROM pg_constraint
            WHERE connamespace = 'public'::regnamespace AND convalidated AND conname IN
            ('CK_m08_trip_supplier_transport', 'CK_m07_goods_receipt_direct_site',
             'FK_m07_goods_receipt_m08_trip_TenantId_DirectSiteTripId',
             'FK_m08_trip_m07_purchase_order_line_TenantId_SupplierPurchaseO~')) <> 4
        OR (SELECT count(*) FROM pg_indexes WHERE schemaname = 'public' AND indexname IN
            ('IX_m07_goods_receipt_TenantId_DirectSiteTripId',
             'IX_m07_goods_receipt_TenantId_SupplierPartyId_SupplierDelivery~',
             'IX_m07_goods_receipt_TenantId_SupplierPartyId',
             'IX_m08_trip_TenantId_SupplierPurchaseOrderLineId_Status')) <> 4
        OR (SELECT count(*) FROM m02_system_role_permission
            WHERE "RoleKey" IN ('SupplierTransportCoordinator', 'DirectSiteReceiptClerk')) < 11
        OR (SELECT is_nullable FROM information_schema.columns WHERE table_schema = 'public'
            AND table_name = 'm08_driver_action' AND column_name = 'DriverId') IS DISTINCT FROM 'YES' THEN
        RAISE EXCEPTION 'Incomplete direct-supply schema or role deployment';
    END IF;
END $verify$;
SELECT current_database() AS database_name, count(*) AS direct_site_receipts
FROM m07_goods_receipt WHERE "DirectSiteTripId" IS NOT NULL;
COMMIT;
