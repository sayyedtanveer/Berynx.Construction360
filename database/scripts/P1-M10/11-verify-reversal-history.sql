-- For databases that ran the earlier 07 script without its EF history insert.
BEGIN;
SET LOCAL search_path = public, pg_catalog, pg_temp;
SET LOCAL lock_timeout = '10s';
DO $target$
BEGIN
    IF current_database() <> 'berynx_construction_dev' AND right(current_database(),5) <> '_test' THEN
        RAISE EXCEPTION 'Unexpected database';
    END IF;
END $target$;
LOCK TABLE "__EFMigrationsHistory" IN EXCLUSIVE MODE;
DO $schema$
BEGIN
    IF NOT EXISTS (SELECT FROM information_schema.columns WHERE table_schema='public' AND table_name='m10_invoice_challan'
        AND column_name='ReleasedAt' AND data_type='timestamp with time zone' AND is_nullable='YES')
        OR NOT EXISTS (SELECT FROM pg_constraint WHERE conrelid='m12_voucher'::regclass AND convalidated
            AND pg_get_constraintdef(oid)='FOREIGN KEY ("TenantId", "ReversalOfVoucherId") REFERENCES m12_voucher("TenantId", "VoucherId") ON DELETE RESTRICT')
        OR EXISTS (SELECT FROM (VALUES
            ('m10_invoice_challan','IX_m10_invoice_challan_TenantId_ChallanId','"ChallanId"','("ReleasedAt" IS NULL)'),
            ('m12_voucher','IX_m12_voucher_TenantId_ReversalOfVoucherId','"ReversalOfVoucherId"','("ReversalOfVoucherId" IS NOT NULL)')
        ) e(tbl,idx,col,predicate) WHERE NOT EXISTS (SELECT FROM pg_index x JOIN pg_class i ON i.oid=x.indexrelid
            WHERE x.indrelid=to_regclass(e.tbl) AND i.relname=e.idx AND x.indisvalid AND x.indisunique AND x.indnatts=2
              AND pg_get_indexdef(i.oid,1,true)='"TenantId"' AND pg_get_indexdef(i.oid,2,true)=e.col
              AND pg_get_expr(x.indpred,x.indrelid)=e.predicate)) THEN
        RAISE EXCEPTION 'Posted invoice reversal schema is incomplete; history not recorded';
    END IF;
END $schema$;
INSERT INTO "__EFMigrationsHistory" ("MigrationId","ProductVersion") VALUES ('20261127181300_P1M10PostedInvoiceReversal','10.0.15')
ON CONFLICT ("MigrationId") DO NOTHING;
COMMIT;
