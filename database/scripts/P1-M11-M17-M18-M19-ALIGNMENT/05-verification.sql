-- A passing run returns zero discrepancy rows and commits the read-only transaction.
BEGIN TRANSACTION READ ONLY;
SET LOCAL search_path = public, pg_catalog, pg_temp;
SELECT current_database() AS database_name, 'public' AS inspected_schema;
WITH expected_columns(tbl, col, typ, required, default_expr) AS (
    VALUES
    ('m19_quality_sample', 'BatchReference', 'character varying(120)', false, NULL),
    ('m19_quality_sample', 'HeatNumber', 'character varying(80)', false, NULL),
    ('m19_quality_sample', 'LotNumber', 'character varying(80)', false, NULL),
    ('m19_quality_sample', 'MaterialGrade', 'character varying(80)', false, NULL),
    ('m19_quality_sample', 'MillCertificateReference', 'character varying(120)', false, NULL),
    ('m19_quality_criteria', 'ProjectId', 'uuid', false, NULL),
    ('m19_quality_criteria', 'SiteId', 'uuid', false, NULL),
    ('m19_dispute', 'ClaimedAmount', 'numeric(18,2)', false, NULL),
    ('m19_dispute', 'CreditNoteId', 'uuid', false, NULL),
    ('m19_dispute', 'ReplacementChallanId', 'uuid', false, NULL),
    ('m19_dispute', 'ResolutionNotes', 'character varying(2000)', false, NULL),
    ('m19_dispute', 'SettledAmount', 'numeric(18,2)', false, NULL),
    ('m11_receipt', 'BankDate', 'date', false, NULL),
    ('m11_receipt', 'BankReference', 'character varying(100)', false, NULL),
    ('m11_receipt', 'IsReconciled', 'boolean', true, 'false'),
    ('m11_receipt', 'WriteOffAt', 'timestamp with time zone', false, NULL),
    ('m11_receipt', 'WriteOffByUserId', 'uuid', false, NULL),
    ('m11_receipt', 'WriteOffReason', 'character varying(1000)', false, NULL),
    ('m11_receipt', 'WrittenOffAmount', 'numeric(18,2)', false, NULL),
    ('m17_campaign', 'TenantId', 'uuid', true, NULL),
    ('m17_campaign', 'CampaignId', 'uuid', true, NULL),
    ('m17_campaign', 'Name', 'character varying(120)', true, NULL),
    ('m17_campaign', 'Status', 'character varying(24)', true, NULL),
    ('m17_campaign', 'TemplateId', 'uuid', false, NULL),
    ('m17_campaign', 'ScheduledAt', 'timestamp with time zone', false, NULL),
    ('m17_campaign', 'Channel', 'character varying(24)', true, NULL),
    ('m17_campaign', 'RecipientCount', 'integer', true, NULL),
    ('m17_campaign', 'SentCount', 'integer', true, NULL),
    ('m17_campaign', 'FailedCount', 'integer', true, NULL),
    ('m17_campaign', 'CreatedByUserId', 'uuid', true, NULL),
    ('m17_campaign', 'CreatedAt', 'timestamp with time zone', true, NULL),
    ('m17_campaign', 'SentAt', 'timestamp with time zone', false, NULL),
    ('m17_campaign', 'Version', 'bigint', true, NULL),
    ('m17_campaign_recipient', 'TenantId', 'uuid', true, NULL),
    ('m17_campaign_recipient', 'RecipientId', 'uuid', true, NULL),
    ('m17_campaign_recipient', 'CampaignId', 'uuid', true, NULL),
    ('m17_campaign_recipient', 'CustomerId', 'uuid', false, NULL),
    ('m17_campaign_recipient', 'ContactName', 'character varying(120)', true, NULL),
    ('m17_campaign_recipient', 'ContactPhone', 'character varying(24)', true, NULL),
    ('m17_campaign_recipient', 'Status', 'character varying(24)', true, NULL),
    ('m17_campaign_recipient', 'FailureReason', 'character varying(500)', false, NULL),
    ('m17_campaign_recipient', 'SentAt', 'timestamp with time zone', false, NULL),
    ('m17_message_template', 'TenantId', 'uuid', true, NULL),
    ('m17_message_template', 'TemplateId', 'uuid', true, NULL),
    ('m17_message_template', 'Name', 'character varying(120)', true, NULL),
    ('m17_message_template', 'Channel', 'character varying(24)', true, NULL),
    ('m17_message_template', 'BodyText', 'character varying(4000)', true, NULL),
    ('m17_message_template', 'HeaderText', 'character varying(200)', false, NULL),
    ('m17_message_template', 'FooterText', 'character varying(200)', false, NULL),
    ('m17_message_template', 'Status', 'character varying(24)', true, NULL),
    ('m17_message_template', 'RejectionReason', 'character varying(500)', false, NULL),
    ('m17_message_template', 'CreatedByUserId', 'uuid', true, NULL),
    ('m17_message_template', 'CreatedAt', 'timestamp with time zone', true, NULL),
    ('m17_message_template', 'Version', 'bigint', true, NULL),
    ('m18_import_batch', 'TenantId', 'uuid', true, NULL),
    ('m18_import_batch', 'BatchId', 'uuid', true, NULL),
    ('m18_import_batch', 'ImportType', 'character varying(40)', true, NULL),
    ('m18_import_batch', 'Status', 'character varying(24)', true, NULL),
    ('m18_import_batch', 'RowCount', 'integer', true, NULL),
    ('m18_import_batch', 'SuccessCount', 'integer', true, NULL),
    ('m18_import_batch', 'ErrorCount', 'integer', true, NULL),
    ('m18_import_batch', 'ErrorSummaryJson', 'character varying(4000)', false, NULL),
    ('m18_import_batch', 'IsDryRun', 'boolean', true, NULL),
    ('m18_import_batch', 'CreatedByUserId', 'uuid', true, NULL),
    ('m18_import_batch', 'CreatedAt', 'timestamp with time zone', true, NULL),
    ('m18_import_batch', 'UndoDeadline', 'timestamp with time zone', false, NULL),
    ('m18_import_batch', 'UndoneAt', 'timestamp with time zone', false, NULL),
    ('m18_import_batch', 'UndoneByUserId', 'uuid', false, NULL),
    ('m18_import_batch', 'Version', 'bigint', true, NULL)
), expected_indexes(tbl, idx, keys, unique_key, primary_key) AS (
    VALUES
    ('m19_quality_criteria', 'IX_m19_quality_criteria_TenantId_SiteId_ProjectId', ARRAY['TenantId', 'SiteId', 'ProjectId'], false, false),
    ('m17_campaign', 'IX_m17_campaign_TenantId_Status', ARRAY['TenantId', 'Status'], false, false),
    ('m17_campaign_recipient', 'IX_m17_campaign_recipient_TenantId_CampaignId_Status', ARRAY['TenantId', 'CampaignId', 'Status'], false, false),
    ('m17_message_template', 'IX_m17_message_template_TenantId_Name', ARRAY['TenantId', 'Name'], true, false),
    ('m18_import_batch', 'IX_m18_import_batch_TenantId_ImportType_CreatedAt', ARRAY['TenantId', 'ImportType', 'CreatedAt'], false, false),
    ('m17_campaign', 'PK_m17_campaign', ARRAY['TenantId', 'CampaignId'], true, true),
    ('m17_campaign_recipient', 'PK_m17_campaign_recipient', ARRAY['TenantId', 'RecipientId'], true, true),
    ('m17_message_template', 'PK_m17_message_template', ARRAY['TenantId', 'TemplateId'], true, true),
    ('m18_import_batch', 'PK_m18_import_batch', ARRAY['TenantId', 'BatchId'], true, true)
), actual_columns AS (
    SELECT r.relname AS tbl, a.attname AS col, format_type(a.atttypid, a.atttypmod) AS typ,
           a.attnotnull AS required, pg_get_expr(d.adbin, d.adrelid) AS default_expr
    FROM pg_attribute a JOIN pg_class r ON r.oid = a.attrelid
    LEFT JOIN pg_attrdef d ON d.adrelid = r.oid AND d.adnum = a.attnum
    WHERE r.relnamespace = 'public'::regnamespace AND r.relkind = 'r' AND a.attnum > 0 AND NOT a.attisdropped
), actual_indexes AS (
    SELECT r.relname AS tbl, i.relname AS idx, x.indisunique, x.indisprimary,
           ARRAY(SELECT a.attname::text FROM unnest(x.indkey) WITH ORDINALITY k(num, ord)
                 JOIN pg_attribute a ON a.attrelid = r.oid AND a.attnum = k.num ORDER BY k.ord) AS keys
    FROM pg_index x JOIN pg_class i ON i.oid = x.indexrelid JOIN pg_class r ON r.oid = x.indrelid
    WHERE r.relnamespace = 'public'::regnamespace AND x.indisvalid AND x.indisready AND x.indpred IS NULL
)
SELECT 'column' AS check_type, e.tbl || '.' || e.col AS mismatch
FROM expected_columns e LEFT JOIN actual_columns a USING (tbl, col)
WHERE (e.typ, e.required, e.default_expr) IS DISTINCT FROM (a.typ, a.required, a.default_expr)
UNION ALL
SELECT 'index', e.idx FROM expected_indexes e LEFT JOIN actual_indexes a USING (tbl, idx)
WHERE (e.keys, e.unique_key, e.primary_key) IS DISTINCT FROM (a.keys, a.indisunique, a.indisprimary)
UNION ALL
SELECT 'history', id FROM (VALUES ('20261128141226_P1M10M11FinancialCompletion'), ('20261208081223_P1M11M17M18M19SchemaAlignment')) expected(id)
WHERE NOT EXISTS (SELECT FROM public."__EFMigrationsHistory" h WHERE h."MigrationId" = expected.id)
ORDER BY 1, 2;
COMMIT;
