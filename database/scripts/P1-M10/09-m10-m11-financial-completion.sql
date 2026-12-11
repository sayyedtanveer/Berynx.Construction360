START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m11_receipt ADD "AdvanceRefundedAmount" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m11_receipt ADD "CancellationReason" character varying(1000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m11_receipt ADD "CancelledAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m11_receipt ADD "ChequeBouncedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m11_receipt ADD "ChequeClearedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m11_receipt ADD "ChequeDepositedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m11_receipt ADD "ChequeStatus" character varying(24);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m10_invoice ADD "BillingModeSnapshot" character varying(24);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m10_invoice ADD "ChargesTaxableAmount" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m10_invoice ADD "IrnCancelReason" character varying(1000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m10_invoice ADD "IrnCancelledAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m10_invoice ADD "PlaceOfSupplyOverrideReason" character varying(1000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m10_invoice ADD "TcsOverridden" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m10_invoice ADD "TcsOverrideReason" character varying(1000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m10_invoice ADD "TcsPriorFySalesSnapshot" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m03_party ADD "BillingMode" character varying(24);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m03_party ADD "TcsApplicable" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m03_party ADD "TcsExemptionReference" text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    ALTER TABLE m03_party ADD "TcsExemptionValidUntil" date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    CREATE TABLE m10_invoice_charge (
        "TenantId" uuid NOT NULL,
        "InvoiceChargeId" uuid NOT NULL,
        "InvoiceId" uuid NOT NULL,
        "SourceTripId" uuid,
        "SourceOrderChargeId" uuid,
        "ChargeTypeId" uuid,
        "ChargeCode" character varying(32) NOT NULL,
        "Description" character varying(240) NOT NULL,
        "SacCode" character varying(16) NOT NULL,
        "TaxableAmount" numeric(18,2) NOT NULL,
        "TaxPercent" numeric(7,4) NOT NULL,
        "CgstAmount" numeric(18,2) NOT NULL,
        "SgstAmount" numeric(18,2) NOT NULL,
        "IgstAmount" numeric(18,2) NOT NULL,
        "TotalAmount" numeric(18,2) NOT NULL,
        "IsWaived" boolean NOT NULL,
        "WaiverReason" character varying(1000),
        "OverrideReason" character varying(1000),
        "TaxSnapshotJson" jsonb NOT NULL,
        CONSTRAINT "PK_m10_invoice_charge" PRIMARY KEY ("TenantId", "InvoiceChargeId"),
        CONSTRAINT "CK_m10_invoice_charge_amounts" CHECK ("TaxableAmount" >= 0 AND "TaxPercent" >= 0 AND "TotalAmount" >= 0),
        CONSTRAINT "FK_m10_invoice_charge_m10_invoice_TenantId_InvoiceId" FOREIGN KEY ("TenantId", "InvoiceId") REFERENCES m10_invoice ("TenantId", "InvoiceId") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    CREATE TABLE m11_note (
        "TenantId" uuid NOT NULL,
        "NoteId" uuid NOT NULL,
        "BranchId" uuid NOT NULL,
        "CustomerPartyId" uuid NOT NULL,
        "InvoiceId" uuid,
        "NoteType" character varying(16) NOT NULL,
        "Number" character varying(16) NOT NULL,
        "NoteDate" date NOT NULL,
        "Status" character varying(24) NOT NULL,
        "ReasonCategory" character varying(32) NOT NULL,
        "Reason" character varying(1000) NOT NULL,
        "TaxTreatment" character varying(24) NOT NULL,
        "TaxableAmount" numeric(18,2) NOT NULL,
        "TaxPercent" numeric(7,4) NOT NULL,
        "CgstAmount" numeric(18,2) NOT NULL,
        "SgstAmount" numeric(18,2) NOT NULL,
        "IgstAmount" numeric(18,2) NOT NULL,
        "RoundOffAmount" numeric(18,2) NOT NULL,
        "TotalAmount" numeric(18,2) NOT NULL,
        "VoucherId" uuid,
        "IdempotencyKey" character varying(100) NOT NULL,
        "Version" bigint NOT NULL,
        "CreatedByUserId" uuid NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "PostedAt" timestamp with time zone,
        "PostedByUserId" uuid,
        "CancelledAt" timestamp with time zone,
        "CancellationReason" character varying(1000),
        CONSTRAINT "PK_m11_note" PRIMARY KEY ("TenantId", "NoteId"),
        CONSTRAINT "CK_m11_note_amounts" CHECK ("TaxableAmount" > 0 AND "TaxPercent" >= 0 AND "TotalAmount" > 0),
        CONSTRAINT "FK_m11_note_m03_party_TenantId_CustomerPartyId" FOREIGN KEY ("TenantId", "CustomerPartyId") REFERENCES m03_party ("TenantId", "PartyId") ON DELETE RESTRICT,
        CONSTRAINT "FK_m11_note_m10_invoice_TenantId_InvoiceId" FOREIGN KEY ("TenantId", "InvoiceId") REFERENCES m10_invoice ("TenantId", "InvoiceId") ON DELETE RESTRICT,
        CONSTRAINT "FK_m11_note_m12_voucher_TenantId_VoucherId" FOREIGN KEY ("TenantId", "VoucherId") REFERENCES m12_voucher ("TenantId", "VoucherId") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    CREATE TABLE m11_note_event (
        "TenantId" uuid NOT NULL,
        "EventId" uuid NOT NULL,
        "NoteId" uuid NOT NULL,
        "ActorUserId" uuid NOT NULL,
        "EventType" character varying(40) NOT NULL,
        "DetailJson" jsonb NOT NULL,
        "OccurredAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_m11_note_event" PRIMARY KEY ("TenantId", "EventId"),
        CONSTRAINT "FK_m11_note_event_m11_note_TenantId_NoteId" FOREIGN KEY ("TenantId", "NoteId") REFERENCES m11_note ("TenantId", "NoteId") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    CREATE INDEX "IX_m10_invoice_charge_TenantId_InvoiceId" ON m10_invoice_charge ("TenantId", "InvoiceId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    CREATE INDEX "IX_m11_note_TenantId_CustomerPartyId_NoteDate_Status" ON m11_note ("TenantId", "CustomerPartyId", "NoteDate", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    CREATE UNIQUE INDEX "IX_m11_note_TenantId_IdempotencyKey" ON m11_note ("TenantId", "IdempotencyKey");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    CREATE INDEX "IX_m11_note_TenantId_InvoiceId" ON m11_note ("TenantId", "InvoiceId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    CREATE INDEX "IX_m11_note_TenantId_VoucherId" ON m11_note ("TenantId", "VoucherId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    CREATE INDEX "IX_m11_note_event_TenantId_NoteId_OccurredAt" ON m11_note_event ("TenantId", "NoteId", "OccurredAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261128141226_P1M10M11FinancialCompletion') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261128141226_P1M10M11FinancialCompletion', '10.0.15');
    END IF;
END $EF$;
COMMIT;

