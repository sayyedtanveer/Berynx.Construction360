BEGIN;
SET LOCAL search_path = public, pg_catalog, pg_temp;
LOCK TABLE "__EFMigrationsHistory" IN EXCLUSIVE MODE;
DO $guard$
BEGIN
 IF (SELECT max("MigrationId" COLLATE "C") FROM "__EFMigrationsHistory") IS DISTINCT FROM '20261211152319_P1M07SupplierOffers' THEN
    RAISE EXCEPTION 'Unexpected migration head';
 END IF;
END $guard$;
SET LOCAL berynx.m02_seed = 'on';
INSERT INTO m02_permission_catalog ("PermissionCode","Module","Action","Description") VALUES
('m17.catalogue.view','m17','catalogue.view','View the promotion catalogue'),
('m07.supplier_sourcing.view','m07','supplier_sourcing.view','View supplier sourcing'),
('m07.supplier_comparison.view','m07','supplier_comparison.view','Compare supplier offers'),
('m07.supplier_sourcing.manage','m07','supplier_sourcing.manage','Manage supplier offers')
ON CONFLICT ("PermissionCode") DO NOTHING;

INSERT INTO m02_role_permission ("TenantId","RoleId","PermissionCode")
SELECT p."TenantId",p."RoleId",a.target
FROM m02_role_permission p JOIN (VALUES
('m07.purchase_orders.view','m07.supplier_sourcing.view'),
('m07.purchase_orders.view','m07.supplier_comparison.view'),
('m07.purchase_orders.create','m07.supplier_sourcing.manage')
) a(source,target) ON p."PermissionCode"=a.source
ON CONFLICT DO NOTHING;

INSERT INTO m02_system_role_permission ("RoleKey","PermissionCode")
SELECT p."RoleKey",a.target
FROM m02_system_role_permission p JOIN (VALUES
('m07.purchase_orders.view','m07.supplier_sourcing.view'),
('m07.purchase_orders.view','m07.supplier_comparison.view'),
('m07.purchase_orders.create','m07.supplier_sourcing.manage')
) a(source,target) ON p."PermissionCode"=a.source
ON CONFLICT DO NOTHING;
INSERT INTO "__EFMigrationsHistory" ("MigrationId","ProductVersion") VALUES ('20261211153000_P1ScreenPermissionCatalogue','10.0.16');
COMMIT;
