START TRANSACTION;
SET LOCAL search_path = public, pg_catalog, pg_temp;
SET LOCAL lock_timeout = '10s';
LOCK TABLE public."__EFMigrationsHistory" IN EXCLUSIVE MODE;
LOCK TABLE m08_trip, m08_driver_action, m07_goods_receipt IN ACCESS EXCLUSIVE MODE;
DO $guard$
BEGIN
    IF current_database() <> 'berynx_construction_dev' AND right(current_database(), 5) <> '_test' THEN
        RAISE EXCEPTION 'Unexpected database';
    END IF;
    IF (SELECT max("MigrationId" COLLATE "C") FROM public."__EFMigrationsHistory")
        IS DISTINCT FROM '20261210114615_P1DirectSupplierReceipt' THEN
        RAISE EXCEPTION 'Unexpected EF migration head';
    END IF;
    IF EXISTS (SELECT FROM m08_trip WHERE "SupplierPurchaseOrderLineId" IS NOT NULL)
        OR EXISTS (SELECT FROM m07_goods_receipt WHERE "DirectSiteTripId" IS NOT NULL)
        OR EXISTS (SELECT FROM m08_driver_action WHERE "DriverId" IS NULL) THEN
        RAISE EXCEPTION 'Direct-supply history exists. Roll forward to preserve its audit trail.';
    END IF;
END $guard$;
ALTER TABLE m07_goods_receipt DROP CONSTRAINT "FK_m07_goods_receipt_m08_trip_TenantId_DirectSiteTripId",
    DROP CONSTRAINT "CK_m07_goods_receipt_direct_site";
ALTER TABLE m08_trip DROP CONSTRAINT "FK_m08_trip_m07_purchase_order_line_TenantId_SupplierPurchaseO~",
    DROP CONSTRAINT "CK_m08_trip_supplier_transport";
DROP INDEX "IX_m08_trip_TenantId_SupplierPurchaseOrderLineId_Status";
DROP INDEX "IX_m07_goods_receipt_TenantId_DirectSiteTripId";
DROP INDEX "IX_m07_goods_receipt_TenantId_SupplierPartyId_SupplierDelivery~";
ALTER TABLE m07_goods_receipt DROP "DirectSiteTripId", DROP "SupplierDeliveryReference", DROP "SupplierDeliveryReferenceKey";
ALTER TABLE m08_trip DROP "SupplierCarrierReference", DROP "SupplierPurchaseOrderLineId";
ALTER TABLE m08_driver_action ALTER COLUMN "DriverId" SET NOT NULL;
-- Preserve audited permission and role history for an owner review.
DELETE FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261210114615_P1DirectSupplierReceipt';
COMMIT;
