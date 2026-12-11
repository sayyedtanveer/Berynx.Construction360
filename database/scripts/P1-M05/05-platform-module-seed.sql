-- Apply after M04/M05 and SaaS Foundation schema deployment.
-- This seed makes existing modules available to the platform catalogue.
-- It does not grant licences, change plans, or add users.
BEGIN;
SET LOCAL search_path = public, pg_catalog, pg_temp;
SET LOCAL lock_timeout = '10s';

DO $prerequisites$
BEGIN
    IF NOT EXISTS (
        SELECT FROM "__EFMigrationsHistory"
        WHERE "MigrationId" = '20261125092036_P1M04M05Foundation'
    ) OR NOT EXISTS (
        SELECT FROM m02_system_role_template WHERE "RoleKey" = 'TenantAdmin'
    ) THEN
        RAISE EXCEPTION 'Apply and verify the M04/M05 and M02 foundations first';
    END IF;
END $prerequisites$;

SET LOCAL berynx.m02_seed = 'on';
INSERT INTO platform_module ("ModuleCode", "Name", "Description", "IsCore", "IsActive", "SortOrder")
VALUES
    ('M04', 'CRM and Enquiries', 'Customer enquiries, assignment and sales follow-up', false, true, 40),
    ('M05', 'Quotations', 'Customer quotations, revisions and issuance', false, true, 50)
ON CONFLICT ("ModuleCode") DO NOTHING;

INSERT INTO m02_permission_catalog ("PermissionCode", "Module", "Action", "Description")
VALUES
    ('m04.enquiries.view', 'm04', 'view', 'View enquiries'),
    ('m04.enquiries.create', 'm04', 'create', 'Create enquiries'),
    ('m04.enquiries.edit', 'm04', 'edit', 'Edit enquiries and manage follow-up'),
    ('m04.enquiries.assign', 'm04', 'edit', 'Assign enquiries'),
    ('m05.quotations.view', 'm05', 'view', 'View quotations'),
    ('m05.quotations.create', 'm05', 'create', 'Create quotations'),
    ('m05.quotations.edit', 'm05', 'edit', 'Edit quotations and create revisions'),
    ('m05.quotations.issue', 'm05', 'edit', 'Issue eligible quotations'),
    ('m05.quotations.cancel', 'm05', 'cancel', 'Cancel eligible quotations')
ON CONFLICT ("PermissionCode") DO NOTHING;

INSERT INTO m02_system_role_permission ("RoleKey", "PermissionCode")
VALUES
    ('TenantAdmin', 'm04.enquiries.view'),
    ('TenantAdmin', 'm04.enquiries.create'),
    ('TenantAdmin', 'm04.enquiries.edit'),
    ('TenantAdmin', 'm04.enquiries.assign'),
    ('TenantAdmin', 'm05.quotations.view'),
    ('TenantAdmin', 'm05.quotations.create'),
    ('TenantAdmin', 'm05.quotations.edit'),
    ('TenantAdmin', 'm05.quotations.issue'),
    ('TenantAdmin', 'm05.quotations.cancel')
ON CONFLICT DO NOTHING;

SELECT m02_seed_tenant("TenantId")
FROM onboarding_tenant
WHERE "Status" IN ('Trial', 'Active')
ORDER BY "TenantId";
COMMIT;
