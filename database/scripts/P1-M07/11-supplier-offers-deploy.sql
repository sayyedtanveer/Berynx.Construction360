START TRANSACTION;
SET LOCAL search_path = public, pg_catalog, pg_temp;
SET LOCAL lock_timeout = '10s';
LOCK TABLE public."__EFMigrationsHistory" IN EXCLUSIVE MODE;
DO $guard$
BEGIN
    IF current_database() <> 'berynx_construction_dev' AND right(current_database(), 5) <> '_test' THEN
        RAISE EXCEPTION 'Unexpected database';
    END IF;
    IF (SELECT max("MigrationId" COLLATE "C") FROM public."__EFMigrationsHistory")
        IS DISTINCT FROM '20261210114615_P1DirectSupplierReceipt' THEN
        RAISE EXCEPTION 'Unexpected EF migration head';
    END IF;
    IF to_regclass('public.m07_supplier_offer') IS NOT NULL THEN
        RAISE EXCEPTION 'Supplier-offer table already exists; reconcile schema and migration history';
    END IF;
END $guard$;

CREATE TABLE m07_supplier_offer (
    "TenantId" uuid NOT NULL,
    "OfferId" uuid NOT NULL,
    "BranchId" uuid NOT NULL,
    "SupplierPartyId" uuid NOT NULL,
    "ProductId" uuid NOT NULL,
    "PlantId" uuid,
    "PurchaseUnitCode" character varying(16) NOT NULL,
    "Rate" numeric(18,4) NOT NULL,
    "EffectiveFrom" date NOT NULL,
    "EffectiveTo" date,
    "MinimumQuantity" numeric(18,4) NOT NULL,
    "LeadTimeDays" integer,
    "PaymentTerms" character varying(1000) NOT NULL,
    "Discount" numeric(18,2),
    "Freight" numeric(18,2),
    "Loading" numeric(18,2),
    "Unloading" numeric(18,2),
    "Pumping" numeric(18,2),
    "OtherCharges" numeric(18,2),
    "Tax" numeric(18,2),
    "RecoverableTax" numeric(18,2),
    "ServiceArea" character varying(160) NOT NULL,
    "Availability" character varying(16) NOT NULL,
    "Preferred" boolean NOT NULL,
    "Active" boolean NOT NULL,
    "Version" bigint NOT NULL,
    CONSTRAINT "PK_m07_supplier_offer" PRIMARY KEY ("TenantId", "OfferId"),
    CONSTRAINT "CK_m07_supplier_offer_base_amounts" CHECK ("Rate" >= 0 AND "MinimumQuantity" >= 0 AND "LeadTimeDays" >= 0),
    CONSTRAINT "CK_m07_supplier_offer_dates" CHECK ("EffectiveTo" IS NULL OR "EffectiveTo" >= "EffectiveFrom"),
    CONSTRAINT "FK_m07_supplier_offer_m03_party_TenantId_SupplierPartyId" FOREIGN KEY ("TenantId", "SupplierPartyId") REFERENCES m03_party ("TenantId", "PartyId") ON DELETE RESTRICT,
    CONSTRAINT "FK_m07_supplier_offer_m03_plant_TenantId_PlantId" FOREIGN KEY ("TenantId", "PlantId") REFERENCES m03_plant ("TenantId", "PlantId") ON DELETE RESTRICT,
    CONSTRAINT "FK_m07_supplier_offer_m03_product_TenantId_ProductId" FOREIGN KEY ("TenantId", "ProductId") REFERENCES m03_product ("TenantId", "ProductId") ON DELETE RESTRICT,
    CONSTRAINT "FK_m07_supplier_offer_m03_unit_TenantId_PurchaseUnitCode" FOREIGN KEY ("TenantId", "PurchaseUnitCode") REFERENCES m03_unit ("TenantId", "UnitCode") ON DELETE RESTRICT
);

CREATE INDEX "IX_m07_supplier_offer_TenantId_BranchId_ProductId_SupplierPart~" ON m07_supplier_offer ("TenantId", "BranchId", "ProductId", "SupplierPartyId", "PlantId", "PurchaseUnitCode", "EffectiveFrom");

CREATE INDEX "IX_m07_supplier_offer_TenantId_BranchId_SupplierPartyId_Produc~" ON m07_supplier_offer ("TenantId", "BranchId", "SupplierPartyId", "ProductId");

CREATE INDEX "IX_m07_supplier_offer_TenantId_PlantId" ON m07_supplier_offer ("TenantId", "PlantId");

CREATE INDEX "IX_m07_supplier_offer_TenantId_ProductId" ON m07_supplier_offer ("TenantId", "ProductId");

CREATE INDEX "IX_m07_supplier_offer_TenantId_PurchaseUnitCode" ON m07_supplier_offer ("TenantId", "PurchaseUnitCode");

CREATE INDEX "IX_m07_supplier_offer_TenantId_SupplierPartyId" ON m07_supplier_offer ("TenantId", "SupplierPartyId");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261211152319_P1M07SupplierOffers', '10.0.16');

COMMIT;

