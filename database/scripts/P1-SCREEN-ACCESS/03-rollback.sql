BEGIN;
SET LOCAL search_path = public, pg_catalog, pg_temp;
LOCK TABLE "__EFMigrationsHistory", m02_role_permission, m02_system_role_permission, m02_permission_catalog IN EXCLUSIVE MODE;
DO $guard$
BEGIN
 IF (SELECT max("MigrationId" COLLATE "C") FROM "__EFMigrationsHistory") IS DISTINCT FROM '20261211153000_P1ScreenPermissionCatalogue' THEN
    RAISE EXCEPTION 'Unexpected migration head';
 END IF;
 IF EXISTS (SELECT 1 FROM m02_role_permission WHERE "PermissionCode" IN ('m17.catalogue.view','m07.supplier_sourcing.view','m07.supplier_comparison.view','m07.supplier_sourcing.manage'))
    OR EXISTS (SELECT 1 FROM m02_system_role_permission WHERE "PermissionCode" IN ('m17.catalogue.view','m07.supplier_sourcing.view','m07.supplier_comparison.view','m07.supplier_sourcing.manage')) THEN
    RAISE EXCEPTION 'Protected screen grants exist. Review their assignment before rollback.';
 END IF;
END $guard$;
DELETE FROM m02_permission_catalog WHERE "PermissionCode" IN ('m17.catalogue.view','m07.supplier_sourcing.view','m07.supplier_comparison.view','m07.supplier_sourcing.manage');
DELETE FROM "__EFMigrationsHistory" WHERE "MigrationId"='20261211153000_P1ScreenPermissionCatalogue';
COMMIT;
