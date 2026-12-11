-- Owner-run bootstrap for the Local Client UAT sales-order test account.
BEGIN;
DO $grant$
DECLARE
    tenant_id uuid;
    user_id uuid;
    role_id constant uuid := 'e5cfb35b-9580-4740-bc12-05340571da71';
    assignment_id constant uuid := '962e576b-f0aa-4681-8ba4-10f7b3e4161d';
    role_key constant text := 'local-uat-m06-own';
    actor constant text := 'database-owner:local-uat-m06';
    codes constant text[] := ARRAY['m06.orders.view', 'm06.orders.create', 'm06.orders.confirm'];
    assignments_added integer;
BEGIN
    IF current_database() <> 'berynx_construction_dev' THEN
        RAISE EXCEPTION 'Run only in berynx_construction_dev';
    END IF;
    PERFORM pg_advisory_xact_lock(hashtextextended(role_key, 0));

    SELECT t."TenantId", u."UserId" INTO STRICT tenant_id, user_id
    FROM onboarding_tenant t JOIN m02_user u ON u."TenantId" = t."TenantId"
    WHERE t."Name" = 'Local Client UAT'
      AND u."Email" = 'client.uat@berynx.local' AND u."Status" = 'Active';

    IF NOT EXISTS (
        SELECT 1 FROM platform_tenant_entitlement e
        WHERE e."TenantId" = tenant_id AND e."ModuleCode" = 'M06' AND e."IsEnabled"
          AND e."EffectiveFrom" <= now() AND (e."EffectiveUntil" IS NULL OR e."EffectiveUntil" > now())
    ) THEN
        RAISE EXCEPTION 'The Local Client UAT M06 licence is not effective';
    END IF;
    IF (SELECT count(*) FROM m02_permission_catalog WHERE "PermissionCode" = ANY(codes)) <> cardinality(codes) THEN
        RAISE EXCEPTION 'Review and apply the M06 permission catalogue seed first';
    END IF;

    INSERT INTO m02_role ("TenantId", "RoleId", "RoleKey", "Name", "Description", "IsSystem", "Version")
    VALUES (tenant_id, role_id, role_key, 'Local UAT M06 own orders',
            'View, create and confirm own UAT sales orders.', false, 1)
    ON CONFLICT ("TenantId", "RoleId") DO NOTHING;

    IF NOT EXISTS (SELECT 1 FROM m02_role r WHERE r."TenantId" = tenant_id AND r."RoleId" = role_id
                   AND r."RoleKey" = role_key AND NOT r."IsSystem" AND r."Version" = 1)
       OR EXISTS (SELECT 1 FROM m02_role_permission p WHERE p."TenantId" = tenant_id AND p."RoleId" = role_id
                  AND NOT (p."PermissionCode" = ANY(codes)))
       OR EXISTS (SELECT 1 FROM m02_user_role a WHERE a."TenantId" = tenant_id AND a."RoleId" = role_id
                  AND (a."UserId", a."AssignmentId", a."ScopeType", a."AssignedBy")
                      IS DISTINCT FROM (user_id, assignment_id, 'Own'::text, actor))
    THEN
        RAISE EXCEPTION 'The reserved UAT role differs from the expected bootstrap state';
    END IF;

    INSERT INTO m02_role_permission ("TenantId", "RoleId", "PermissionCode")
    SELECT tenant_id, role_id, code FROM unnest(codes) AS c(code)
    ON CONFLICT DO NOTHING;

    INSERT INTO m02_user_role ("TenantId", "AssignmentId", "UserId", "RoleId", "ScopeType", "AssignedAt", "AssignedBy")
    VALUES (tenant_id, assignment_id, user_id, role_id, 'Own', now(), actor)
    ON CONFLICT ("TenantId", "AssignmentId") DO NOTHING;
    GET DIAGNOSTICS assignments_added = ROW_COUNT;

    IF NOT EXISTS (SELECT 1 FROM m02_user_role a WHERE a."TenantId" = tenant_id AND a."RoleId" = role_id
                   AND a."AssignmentId" = assignment_id AND a."UserId" = user_id
                   AND a."ScopeType" = 'Own' AND a."AssignedBy" = actor)
    THEN
        RAISE EXCEPTION 'The reserved UAT assignment differs from the expected bootstrap state';
    END IF;

    IF assignments_added = 1 THEN
        INSERT INTO m02_audit_event
            ("TenantId", "EventId", "ActorSubject", "Action", "EntityType", "EntityId", "Before", "After", "Reason", "At")
        VALUES (tenant_id, gen_random_uuid(), actor, 'Local UAT role assigned', 'Role', role_id, '{}'::jsonb,
                jsonb_build_object('userId', user_id, 'scopeType', 'Own', 'permissions', codes),
                'M06 sales-order end-to-end validation', now());
    END IF;
END $grant$;

SELECT u."Email", a."ScopeType", p."PermissionCode"
FROM m02_user_role a
JOIN m02_user u ON (u."TenantId", u."UserId") = (a."TenantId", a."UserId")
JOIN m02_role_permission p ON (p."TenantId", p."RoleId") = (a."TenantId", a."RoleId")
WHERE a."AssignmentId" = '962e576b-f0aa-4681-8ba4-10f7b3e4161d'
  AND u."Email" = 'client.uat@berynx.local'
ORDER BY p."PermissionCode";
COMMIT;
