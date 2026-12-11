-- Add missing EF relationship indexes on legacy M02 deployments.
BEGIN;
SET LOCAL search_path = public, pg_catalog, pg_temp;
SET LOCAL lock_timeout = '10s';
DO $target$
BEGIN
    IF current_database() <> 'berynx_construction_dev' AND right(current_database(),5) <> '_test' THEN
        RAISE EXCEPTION 'Unexpected database';
    END IF;
END $target$;
CREATE INDEX IF NOT EXISTS "IX_m02_approval_decision_TenantId_ActorUserId" ON m02_approval_decision ("TenantId", "ActorUserId");
CREATE INDEX IF NOT EXISTS "IX_m02_approval_decision_TenantId_RequestId" ON m02_approval_decision ("TenantId", "RequestId");
CREATE INDEX IF NOT EXISTS "IX_m02_approval_level_TenantId_ApproverRoleId" ON m02_approval_level ("TenantId", "ApproverRoleId");
CREATE INDEX IF NOT EXISTS "IX_m02_approval_level_TenantId_ApproverUserId" ON m02_approval_level ("TenantId", "ApproverUserId");
CREATE INDEX IF NOT EXISTS "IX_m02_approval_level_TenantId_EscalationRoleId" ON m02_approval_level ("TenantId", "EscalationRoleId");
CREATE INDEX IF NOT EXISTS "IX_m02_approval_level_TenantId_EscalationUserId" ON m02_approval_level ("TenantId", "EscalationUserId");
CREATE INDEX IF NOT EXISTS "IX_m02_approval_request_TenantId_OwnerUserId" ON m02_approval_request ("TenantId", "OwnerUserId");
CREATE INDEX IF NOT EXISTS "IX_m02_approval_request_TenantId_RequesterUserId" ON m02_approval_request ("TenantId", "RequesterUserId");
CREATE INDEX IF NOT EXISTS "IX_m02_approval_request_TenantId_RuleId" ON m02_approval_request ("TenantId", "RuleId");
CREATE INDEX IF NOT EXISTS "IX_m02_approval_task_assignment_TenantId_ApproverUserId" ON m02_approval_task_assignment ("TenantId", "ApproverUserId");
CREATE INDEX IF NOT EXISTS "IX_m02_approval_task_assignment_TenantId_AssignedByUserId" ON m02_approval_task_assignment ("TenantId", "AssignedByUserId");
CREATE INDEX IF NOT EXISTS "IX_m02_delegation_TenantId_DelegateUserId" ON m02_delegation ("TenantId", "DelegateUserId");
CREATE INDEX IF NOT EXISTS "IX_m02_delegation_TenantId_DelegatorUserId" ON m02_delegation ("TenantId", "DelegatorUserId");
CREATE INDEX IF NOT EXISTS "IX_m02_notification_TenantId_RecipientUserId" ON m02_notification ("TenantId", "RecipientUserId");
CREATE INDEX IF NOT EXISTS "IX_m02_provider_session_TenantId_UserId" ON m02_provider_session ("TenantId", "UserId");
CREATE INDEX IF NOT EXISTS "IX_m02_role_TenantId_ClonedFromRoleId" ON m02_role ("TenantId", "ClonedFromRoleId");
CREATE INDEX IF NOT EXISTS "IX_m02_role_permission_PermissionCode" ON m02_role_permission ("PermissionCode");
-- The earlier M02 package used a partial index. Build its replacement before retiring it.
DO $identity_index$
BEGIN
    IF EXISTS (SELECT FROM pg_index x
        WHERE x.indexrelid=to_regclass('public."IX_m02_user_TenantId_IdentityUserId"') AND x.indrelid='public.m02_user'::regclass
          AND x.indisunique AND x.indnatts=2 AND pg_get_indexdef(x.indexrelid,1,true)='"TenantId"'
          AND pg_get_indexdef(x.indexrelid,2,true)='"IdentityUserId"'
          AND pg_get_expr(x.indpred,x.indrelid)='("IdentityUserId" IS NOT NULL)') THEN
        CREATE UNIQUE INDEX m02_identity_full_replacement ON m02_user ("TenantId","IdentityUserId");
        DROP INDEX "IX_m02_user_TenantId_IdentityUserId";
        ALTER INDEX m02_identity_full_replacement RENAME TO "IX_m02_user_TenantId_IdentityUserId";
    END IF;
END $identity_index$;
CREATE UNIQUE INDEX IF NOT EXISTS "IX_m02_user_TenantId_IdentityUserId" ON m02_user ("TenantId", "IdentityUserId");
CREATE INDEX IF NOT EXISTS "IX_m02_user_role_TenantId_RoleId" ON m02_user_role ("TenantId", "RoleId");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_m02_user_role_TenantId_UserId_RoleId_ScopeType_ScopeId" ON m02_user_role ("TenantId", "UserId", "RoleId", "ScopeType", "ScopeId");
COMMIT;
