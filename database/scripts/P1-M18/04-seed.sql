-- Expose the implemented M18 import module to the existing entitlement and role editors.
BEGIN;
INSERT INTO platform_module ("ModuleCode","Name","Description","IsCore","IsActive","SortOrder")
VALUES ('M18','Platform services','Document and import services',false,true,180)
ON CONFLICT ("ModuleCode") DO NOTHING;

INSERT INTO m02_permission_catalog ("PermissionCode","Module","Action","Description") VALUES
    ('m18.import.view','m18','import.view','View tenant import batches'),
    ('m18.import.manage','m18','import.manage','Manage tenant import batches')
ON CONFLICT ("PermissionCode") DO NOTHING;
COMMIT;
