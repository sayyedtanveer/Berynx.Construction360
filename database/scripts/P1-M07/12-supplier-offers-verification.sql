BEGIN TRANSACTION READ ONLY;
SET LOCAL search_path = public, pg_catalog, pg_temp;

DO $verify$
DECLARE
    offer_table regclass := to_regclass('public.m07_supplier_offer');
    missing_names text;
BEGIN
    IF NOT EXISTS (
        SELECT FROM public."__EFMigrationsHistory"
        WHERE "MigrationId" = '20261211152319_P1M07SupplierOffers'
    ) THEN
        RAISE EXCEPTION 'Supplier-offer migration is missing from EF history';
    END IF;

    IF offer_table IS NULL THEN
        RAISE EXCEPTION 'Supplier-offer table is missing';
    END IF;

    SELECT string_agg(expected.name, ', ' ORDER BY expected.name)
    INTO missing_names
    FROM (VALUES
        ('PK_m07_supplier_offer', 'p'),
        ('CK_m07_supplier_offer_base_amounts', 'c'),
        ('CK_m07_supplier_offer_dates', 'c'),
        ('FK_m07_supplier_offer_m03_party_TenantId_SupplierPartyId', 'f'),
        ('FK_m07_supplier_offer_m03_plant_TenantId_PlantId', 'f'),
        ('FK_m07_supplier_offer_m03_product_TenantId_ProductId', 'f'),
        ('FK_m07_supplier_offer_m03_unit_TenantId_PurchaseUnitCode', 'f')
    ) AS expected(name, kind)
    WHERE NOT EXISTS (
        SELECT FROM pg_constraint c
        WHERE c.conrelid = offer_table AND c.conname = expected.name
            AND c.contype::text = expected.kind AND c.convalidated
            AND (expected.kind <> 'f' OR c.confdeltype = 'r')
    );
    IF missing_names IS NOT NULL THEN
        RAISE EXCEPTION 'Missing or unexpected supplier-offer constraints: %', missing_names;
    END IF;

    SELECT string_agg(expected.name, ', ' ORDER BY expected.name)
    INTO missing_names
    FROM (VALUES
        ('PK_m07_supplier_offer'),
        ('IX_m07_supplier_offer_TenantId_BranchId_ProductId_SupplierPart~'),
        ('IX_m07_supplier_offer_TenantId_BranchId_SupplierPartyId_Produc~'),
        ('IX_m07_supplier_offer_TenantId_PlantId'),
        ('IX_m07_supplier_offer_TenantId_ProductId'),
        ('IX_m07_supplier_offer_TenantId_PurchaseUnitCode'),
        ('IX_m07_supplier_offer_TenantId_SupplierPartyId')
    ) AS expected(name)
    WHERE NOT EXISTS (
        SELECT FROM pg_index i JOIN pg_class idx ON idx.oid = i.indexrelid
        WHERE i.indrelid = offer_table AND idx.relname = expected.name
            AND i.indisvalid AND i.indisready
    );
    IF missing_names IS NOT NULL THEN
        RAISE EXCEPTION 'Missing or invalid supplier-offer indexes: %', missing_names;
    END IF;
END $verify$;

SELECT "MigrationId", "ProductVersion"
FROM public."__EFMigrationsHistory"
WHERE "MigrationId" = '20261211152319_P1M07SupplierOffers';

SELECT column_name, data_type, is_nullable, numeric_precision, numeric_scale
FROM information_schema.columns
WHERE table_schema = 'public' AND table_name = 'm07_supplier_offer'
ORDER BY ordinal_position;

SELECT c.conname, c.convalidated, pg_get_constraintdef(c.oid) AS definition
FROM pg_constraint c JOIN pg_class t ON t.oid = c.conrelid
JOIN pg_namespace n ON n.oid = t.relnamespace
WHERE n.nspname = 'public' AND t.relname = 'm07_supplier_offer'
ORDER BY c.conname;

SELECT indexname, indexdef
FROM pg_indexes
WHERE schemaname = 'public' AND tablename = 'm07_supplier_offer'
ORDER BY indexname;

COMMIT;
