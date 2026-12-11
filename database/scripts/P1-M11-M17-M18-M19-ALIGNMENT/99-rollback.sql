START TRANSACTION;
SET LOCAL search_path = public, pg_catalog, pg_temp;
SET LOCAL lock_timeout = '10s';
DO $guard$
BEGIN
    IF current_database() <> 'berynx_construction_dev' AND right(current_database(), 5) <> '_test' THEN
        RAISE EXCEPTION 'Expected berynx_construction_dev or a disposable database ending in _test';
    END IF;
END $guard$;
LOCK TABLE public."__EFMigrationsHistory" IN EXCLUSIVE MODE;
DO $history$
BEGIN
    IF (SELECT max("MigrationId" COLLATE "C") FROM public."__EFMigrationsHistory") IS DISTINCT FROM '20261208081223_P1M11M17M18M19SchemaAlignment' THEN
        RAISE EXCEPTION 'Unexpected migration history. Expected latest migration 20261208081223_P1M11M17M18M19SchemaAlignment';
    END IF;
END $history$;
LOCK TABLE public.m11_receipt, public.m17_campaign, public.m17_campaign_recipient, public.m17_message_template, public.m18_import_batch, public.m19_dispute, public.m19_quality_criteria, public.m19_quality_sample IN ACCESS EXCLUSIVE MODE;
DO $data$
BEGIN
    IF EXISTS (SELECT FROM public.m17_campaign)
        OR EXISTS (SELECT FROM public.m17_campaign_recipient)
        OR EXISTS (SELECT FROM public.m17_message_template)
        OR EXISTS (SELECT FROM public.m18_import_batch)
        OR EXISTS (SELECT FROM public.m19_quality_sample WHERE "BatchReference" IS NOT NULL OR "HeatNumber" IS NOT NULL OR "LotNumber" IS NOT NULL OR "MaterialGrade" IS NOT NULL OR "MillCertificateReference" IS NOT NULL)
        OR EXISTS (SELECT FROM public.m19_quality_criteria WHERE "ProjectId" IS NOT NULL OR "SiteId" IS NOT NULL)
        OR EXISTS (SELECT FROM public.m19_dispute WHERE "ClaimedAmount" IS NOT NULL OR "CreditNoteId" IS NOT NULL OR "ReplacementChallanId" IS NOT NULL OR "ResolutionNotes" IS NOT NULL OR "SettledAmount" IS NOT NULL)
        OR EXISTS (SELECT FROM public.m11_receipt WHERE "BankDate" IS NOT NULL OR "BankReference" IS NOT NULL OR "IsReconciled" IS DISTINCT FROM FALSE OR "WriteOffAt" IS NOT NULL OR "WriteOffByUserId" IS NOT NULL OR "WriteOffReason" IS NOT NULL OR "WrittenOffAmount" IS NOT NULL) THEN
        RAISE EXCEPTION 'Rollback refused: new tables or fields contain business data';
    END IF;
END $data$;

DROP TABLE m17_campaign;

DROP TABLE m17_campaign_recipient;

DROP TABLE m17_message_template;

DROP TABLE m18_import_batch;

DROP INDEX "IX_m19_quality_criteria_TenantId_SiteId_ProjectId";

ALTER TABLE m19_quality_sample DROP COLUMN "BatchReference";

ALTER TABLE m19_quality_sample DROP COLUMN "HeatNumber";

ALTER TABLE m19_quality_sample DROP COLUMN "LotNumber";

ALTER TABLE m19_quality_sample DROP COLUMN "MaterialGrade";

ALTER TABLE m19_quality_sample DROP COLUMN "MillCertificateReference";

ALTER TABLE m19_quality_criteria DROP COLUMN "ProjectId";

ALTER TABLE m19_quality_criteria DROP COLUMN "SiteId";

ALTER TABLE m19_dispute DROP COLUMN "ClaimedAmount";

ALTER TABLE m19_dispute DROP COLUMN "CreditNoteId";

ALTER TABLE m19_dispute DROP COLUMN "ReplacementChallanId";

ALTER TABLE m19_dispute DROP COLUMN "ResolutionNotes";

ALTER TABLE m19_dispute DROP COLUMN "SettledAmount";

ALTER TABLE m11_receipt DROP COLUMN "BankDate";

ALTER TABLE m11_receipt DROP COLUMN "BankReference";

ALTER TABLE m11_receipt DROP COLUMN "IsReconciled";

ALTER TABLE m11_receipt DROP COLUMN "WriteOffAt";

ALTER TABLE m11_receipt DROP COLUMN "WriteOffByUserId";

ALTER TABLE m11_receipt DROP COLUMN "WriteOffReason";

ALTER TABLE m11_receipt DROP COLUMN "WrittenOffAmount";

DELETE FROM "__EFMigrationsHistory"
WHERE "MigrationId" = '20261208081223_P1M11M17M18M19SchemaAlignment';

COMMIT;
