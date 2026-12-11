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
        IS DISTINCT FROM '20261211152319_P1M07SupplierOffers' THEN
        RAISE EXCEPTION 'Supplier offers must be the current migration head';
    END IF;
END $guard$;

LOCK TABLE public.m07_supplier_offer IN ACCESS EXCLUSIVE MODE;
LOCK TABLE public.m07_activity IN SHARE MODE;

DO $guard$
BEGIN
    IF EXISTS (SELECT 1 FROM public.m07_supplier_offer) OR EXISTS (
        SELECT 1 FROM public.m07_activity
        WHERE "EntityType" = 'SupplierOffer'
           OR ("EntityType" = 'PurchaseOrder' AND "Action" = 'Supplier offers selected')
    ) THEN
        RAISE EXCEPTION 'Supplier-offer records or purchase-order evidence exist; rollback refused';
    END IF;
END $guard$;

DROP TABLE public.m07_supplier_offer;
DELETE FROM public."__EFMigrationsHistory" WHERE "MigrationId" = '20261211152319_P1M07SupplierOffers';
COMMIT;
