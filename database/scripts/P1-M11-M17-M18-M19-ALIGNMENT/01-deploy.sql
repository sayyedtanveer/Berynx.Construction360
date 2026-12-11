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
    IF (SELECT max("MigrationId" COLLATE "C") FROM public."__EFMigrationsHistory") IS DISTINCT FROM '20261128141226_P1M10M11FinancialCompletion' THEN
        RAISE EXCEPTION 'Unexpected migration history. Expected latest migration 20261128141226_P1M10M11FinancialCompletion';
    END IF;
END $history$;

ALTER TABLE m19_quality_sample ADD "BatchReference" character varying(120);

ALTER TABLE m19_quality_sample ADD "HeatNumber" character varying(80);

ALTER TABLE m19_quality_sample ADD "LotNumber" character varying(80);

ALTER TABLE m19_quality_sample ADD "MaterialGrade" character varying(80);

ALTER TABLE m19_quality_sample ADD "MillCertificateReference" character varying(120);

ALTER TABLE m19_quality_criteria ADD "ProjectId" uuid;

ALTER TABLE m19_quality_criteria ADD "SiteId" uuid;

ALTER TABLE m19_dispute ADD "ClaimedAmount" numeric(18,2);

ALTER TABLE m19_dispute ADD "CreditNoteId" uuid;

ALTER TABLE m19_dispute ADD "ReplacementChallanId" uuid;

ALTER TABLE m19_dispute ADD "ResolutionNotes" character varying(2000);

ALTER TABLE m19_dispute ADD "SettledAmount" numeric(18,2);

ALTER TABLE m11_receipt ADD "BankDate" date;

ALTER TABLE m11_receipt ADD "BankReference" character varying(100);

ALTER TABLE m11_receipt ADD "IsReconciled" boolean NOT NULL DEFAULT FALSE;

ALTER TABLE m11_receipt ADD "WriteOffAt" timestamp with time zone;

ALTER TABLE m11_receipt ADD "WriteOffByUserId" uuid;

ALTER TABLE m11_receipt ADD "WriteOffReason" character varying(1000);

ALTER TABLE m11_receipt ADD "WrittenOffAmount" numeric(18,2);

CREATE TABLE m17_campaign (
    "TenantId" uuid NOT NULL,
    "CampaignId" uuid NOT NULL,
    "Name" character varying(120) NOT NULL,
    "Status" character varying(24) NOT NULL,
    "TemplateId" uuid,
    "ScheduledAt" timestamp with time zone,
    "Channel" character varying(24) NOT NULL,
    "RecipientCount" integer NOT NULL,
    "SentCount" integer NOT NULL,
    "FailedCount" integer NOT NULL,
    "CreatedByUserId" uuid NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "SentAt" timestamp with time zone,
    "Version" bigint NOT NULL,
    CONSTRAINT "PK_m17_campaign" PRIMARY KEY ("TenantId", "CampaignId")
);

CREATE TABLE m17_campaign_recipient (
    "TenantId" uuid NOT NULL,
    "RecipientId" uuid NOT NULL,
    "CampaignId" uuid NOT NULL,
    "CustomerId" uuid,
    "ContactName" character varying(120) NOT NULL,
    "ContactPhone" character varying(24) NOT NULL,
    "Status" character varying(24) NOT NULL,
    "FailureReason" character varying(500),
    "SentAt" timestamp with time zone,
    CONSTRAINT "PK_m17_campaign_recipient" PRIMARY KEY ("TenantId", "RecipientId")
);

CREATE TABLE m17_message_template (
    "TenantId" uuid NOT NULL,
    "TemplateId" uuid NOT NULL,
    "Name" character varying(120) NOT NULL,
    "Channel" character varying(24) NOT NULL,
    "BodyText" character varying(4000) NOT NULL,
    "HeaderText" character varying(200),
    "FooterText" character varying(200),
    "Status" character varying(24) NOT NULL,
    "RejectionReason" character varying(500),
    "CreatedByUserId" uuid NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "Version" bigint NOT NULL,
    CONSTRAINT "PK_m17_message_template" PRIMARY KEY ("TenantId", "TemplateId")
);

CREATE TABLE m18_import_batch (
    "TenantId" uuid NOT NULL,
    "BatchId" uuid NOT NULL,
    "ImportType" character varying(40) NOT NULL,
    "Status" character varying(24) NOT NULL,
    "RowCount" integer NOT NULL,
    "SuccessCount" integer NOT NULL,
    "ErrorCount" integer NOT NULL,
    "ErrorSummaryJson" character varying(4000),
    "IsDryRun" boolean NOT NULL,
    "CreatedByUserId" uuid NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UndoDeadline" timestamp with time zone,
    "UndoneAt" timestamp with time zone,
    "UndoneByUserId" uuid,
    "Version" bigint NOT NULL,
    CONSTRAINT "PK_m18_import_batch" PRIMARY KEY ("TenantId", "BatchId")
);

CREATE INDEX "IX_m19_quality_criteria_TenantId_SiteId_ProjectId" ON m19_quality_criteria ("TenantId", "SiteId", "ProjectId");

CREATE INDEX "IX_m17_campaign_TenantId_Status" ON m17_campaign ("TenantId", "Status");

CREATE INDEX "IX_m17_campaign_recipient_TenantId_CampaignId_Status" ON m17_campaign_recipient ("TenantId", "CampaignId", "Status");

CREATE UNIQUE INDEX "IX_m17_message_template_TenantId_Name" ON m17_message_template ("TenantId", "Name");

CREATE INDEX "IX_m18_import_batch_TenantId_ImportType_CreatedAt" ON m18_import_batch ("TenantId", "ImportType", "CreatedAt");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261208081223_P1M11M17M18M19SchemaAlignment', '10.0.15');

COMMIT;
