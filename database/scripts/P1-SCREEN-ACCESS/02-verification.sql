BEGIN READ ONLY;
SELECT "MigrationId" FROM "__EFMigrationsHistory" WHERE "MigrationId"='20261211153000_P1ScreenPermissionCatalogue';
SELECT "PermissionCode","Module","Action" FROM m02_permission_catalog WHERE "PermissionCode" IN ('m17.catalogue.view','m07.supplier_sourcing.view','m07.supplier_comparison.view','m07.supplier_sourcing.manage') ORDER BY 1;
SELECT "PermissionCode",count(*) FROM m02_role_permission WHERE "PermissionCode" IN ('m17.catalogue.view','m07.supplier_sourcing.view','m07.supplier_comparison.view','m07.supplier_sourcing.manage') GROUP BY 1 ORDER BY 1;
COMMIT;
