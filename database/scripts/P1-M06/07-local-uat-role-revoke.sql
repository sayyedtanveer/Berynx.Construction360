-- Owner-run rollback of the exact Local Client UAT bootstrap assignment.
BEGIN;
DO $revoke$
BEGIN
    IF current_database() <> 'berynx_construction_dev' THEN
        RAISE EXCEPTION 'Run only in berynx_construction_dev';
    END IF;
    PERFORM pg_advisory_xact_lock(hashtextextended('local-uat-m06-own', 0));
END $revoke$;

WITH revoked AS (
    DELETE FROM m02_user_role a
    USING onboarding_tenant t, m02_user u, m02_role r
    WHERE t."TenantId" = a."TenantId" AND t."Name" = 'Local Client UAT'
      AND (u."TenantId", u."UserId") = (a."TenantId", a."UserId")
      AND u."Email" = 'client.uat@berynx.local'
      AND (r."TenantId", r."RoleId") = (a."TenantId", a."RoleId")
      AND r."RoleKey" = 'local-uat-m06-own' AND NOT r."IsSystem"
      AND a."AssignmentId" = '962e576b-f0aa-4681-8ba4-10f7b3e4161d'
      AND a."RoleId" = 'e5cfb35b-9580-4740-bc12-05340571da71'
      AND a."ScopeType" = 'Own' AND a."AssignedBy" = 'database-owner:local-uat-m06'
    RETURNING a."TenantId", a."RoleId", a."UserId"
)
INSERT INTO m02_audit_event
    ("TenantId", "EventId", "ActorSubject", "Action", "EntityType", "EntityId", "Before", "After", "Reason", "At")
SELECT "TenantId", gen_random_uuid(), 'database-owner:local-uat-m06', 'Local UAT role revoked', 'Role', "RoleId",
       jsonb_build_object('userId', "UserId", 'scopeType', 'Own'), '{}'::jsonb,
       'Rollback M06 sales-order end-to-end validation grant', now()
FROM revoked;
COMMIT;
