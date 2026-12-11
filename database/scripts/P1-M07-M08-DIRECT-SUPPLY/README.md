# Supplier-arranged dispatch and direct-site receipts

This upgrade implements the approved direct-supply slice of RMC-P1B-09 and RMC-P1B-10. It adds optional, tenant-scoped links from a trip to its purchase commitment and from a goods receipt to the arrived supplier load. Existing trip and goods receipt rows require no backfill.

## Execution order

1. Verify the current EF migration head is `20261210111409_P1M07SupplierSettlement` and that the M02, M07 and M08 base permissions are present. Where the M08 catalogue has not been populated, run [the M08 base seed](../P1-M08/04-seed.sql).
2. Run [01-deploy.sql](01-deploy.sql) with stop-on-error. The transaction adds the schema and advances history to `20261210114615_P1DirectSupplierReceipt`.
3. Run [05-verification.sql](05-verification.sql). It checks the migration row, validated foreign keys and checks, receipt uniqueness indexes, nullable driver on the action log and the new role permissions.
4. Deploy the matching application build. Assign Supplier transport coordinator and Direct-site receipt clerk only within the relevant tenant and branches or plants. The script registers role templates with the existing M02 seeder. Tenant role assignments and module entitlements use the existing administrative workflow.

[99-rollback.sql](99-rollback.sql) reverses the schema before direct-supply activity exists. It stops when a supplier-arranged trip, direct-site receipt or driverless action is present. The rollback preserves role and permission history for access review. Use a corrective migration once transactions exist.
