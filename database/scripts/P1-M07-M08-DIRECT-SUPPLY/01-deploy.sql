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
        IS DISTINCT FROM '20261210111409_P1M07SupplierSettlement' THEN
        RAISE EXCEPTION 'Unexpected EF migration head';
    END IF;
END $guard$;

ALTER TABLE m08_trip ADD "SupplierCarrierReference" character varying(100);
ALTER TABLE m08_trip ADD "SupplierPurchaseOrderLineId" uuid;
ALTER TABLE m08_driver_action ALTER COLUMN "DriverId" DROP NOT NULL;
ALTER TABLE m07_goods_receipt ADD "DirectSiteTripId" uuid;
ALTER TABLE m07_goods_receipt ADD "SupplierDeliveryReference" character varying(100);
ALTER TABLE m07_goods_receipt ADD "SupplierDeliveryReferenceKey" character varying(100);

CREATE INDEX "IX_m08_trip_TenantId_SupplierPurchaseOrderLineId_Status"
    ON m08_trip ("TenantId", "SupplierPurchaseOrderLineId", "Status");
ALTER TABLE m08_trip ADD CONSTRAINT "CK_m08_trip_supplier_transport"
    CHECK (("SupplierPurchaseOrderLineId" IS NULL AND "SupplierCarrierReference" IS NULL)
        OR ("SupplierPurchaseOrderLineId" IS NOT NULL AND NULLIF(btrim("SupplierCarrierReference"), '') IS NOT NULL
            AND "VehicleId" IS NULL AND "DriverId" IS NULL));

CREATE UNIQUE INDEX "IX_m07_goods_receipt_TenantId_DirectSiteTripId"
    ON m07_goods_receipt ("TenantId", "DirectSiteTripId") WHERE "DirectSiteTripId" IS NOT NULL AND "Status" <> 'Cancelled';
CREATE UNIQUE INDEX "IX_m07_goods_receipt_TenantId_SupplierPartyId_SupplierDelivery~"
    ON m07_goods_receipt ("TenantId", "SupplierPartyId", "SupplierDeliveryReferenceKey")
    WHERE "SupplierDeliveryReferenceKey" IS NOT NULL AND "Status" <> 'Cancelled';
ALTER TABLE m07_goods_receipt ADD CONSTRAINT "CK_m07_goods_receipt_direct_site"
    CHECK (("DirectSiteTripId" IS NULL AND "SupplierDeliveryReference" IS NULL AND "SupplierDeliveryReferenceKey" IS NULL)
        OR ("DirectSiteTripId" IS NOT NULL AND "SiteId" IS NOT NULL
            AND NULLIF(btrim("SupplierDeliveryReference"), '') IS NOT NULL
            AND NULLIF(btrim("SupplierDeliveryReferenceKey"), '') IS NOT NULL));
ALTER TABLE m07_goods_receipt ADD CONSTRAINT "FK_m07_goods_receipt_m08_trip_TenantId_DirectSiteTripId"
    FOREIGN KEY ("TenantId", "DirectSiteTripId") REFERENCES m08_trip ("TenantId", "TripId") ON DELETE RESTRICT;
ALTER TABLE m08_trip ADD CONSTRAINT "FK_m08_trip_m07_purchase_order_line_TenantId_SupplierPurchaseO~"
    FOREIGN KEY ("TenantId", "SupplierPurchaseOrderLineId") REFERENCES m07_purchase_order_line ("TenantId", "PurchaseOrderLineId") ON DELETE RESTRICT;

INSERT INTO m02_permission_catalog ("PermissionCode", "Module", "Action", "Description") VALUES
    ('m08.trips.supplier_transport', 'm08', 'trips.supplier_transport', 'Plan and record supplier-arranged transport'),
    ('m07.goods_receipts.direct_site', 'm07', 'goods_receipts.direct_site', 'Record direct-site supplier acknowledgements')
ON CONFLICT ("PermissionCode") DO NOTHING;

INSERT INTO m02_system_role_template ("RoleKey", "Name", "Description") VALUES
    ('SupplierTransportCoordinator', 'Supplier transport coordinator', 'Plan and record supplier-arranged loads within assigned scope'),
    ('DirectSiteReceiptClerk', 'Direct-site receipt clerk', 'Record supplier site receipts within assigned scope')
ON CONFLICT ("RoleKey") DO NOTHING;

INSERT INTO m02_system_role_permission ("RoleKey", "PermissionCode") VALUES
    ('SupplierTransportCoordinator', 'm08.dispatch.view'),
    ('SupplierTransportCoordinator', 'm08.trips.plan'),
    ('SupplierTransportCoordinator', 'm08.trips.update'),
    ('SupplierTransportCoordinator', 'm08.trips.supplier_transport'),
    ('SupplierTransportCoordinator', 'm07.purchase_orders.view'),
    ('DirectSiteReceiptClerk', 'm08.dispatch.view'),
    ('DirectSiteReceiptClerk', 'm07.purchase_orders.view'),
    ('DirectSiteReceiptClerk', 'm07.goods_receipts.view'),
    ('DirectSiteReceiptClerk', 'm07.goods_receipts.create'),
    ('DirectSiteReceiptClerk', 'm07.goods_receipts.post'),
    ('DirectSiteReceiptClerk', 'm07.goods_receipts.direct_site')
ON CONFLICT DO NOTHING;

SELECT m02_seed_tenant("TenantId") FROM onboarding_tenant ORDER BY "TenantId";

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261210114615_P1DirectSupplierReceipt', '10.0.15');
COMMIT;
