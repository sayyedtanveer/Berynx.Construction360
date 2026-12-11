using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Berynx.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class P1M11ApprovedWriteOffAndPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing M06-M19 seeds use resource.action codes. Keep legacy action names valid.
            migrationBuilder.Sql("""
                ALTER TABLE m02_permission_catalog DROP CONSTRAINT IF EXISTS "m02_permission_catalog_Action_check";
                ALTER TABLE m02_permission_catalog ADD CONSTRAINT "m02_permission_catalog_Action_check"
                    CHECK ("Action" IN ('view','create','edit','approve','cancel','export','print','view_cost','deactivate','import','override')
                        OR ("PermissionCode" = "Module" || '.' || "Action" AND "Action" ~ '^[a-z0-9_]+([.][a-z0-9_]+)+$'));
                INSERT INTO m02_permission_catalog ("PermissionCode","Module","Action","Description") VALUES
                    ('m11.receipts.reconcile','m11','receipts.reconcile','Reconcile posted bank receipts in assigned branches'),
                    ('m11.receipts.writeoff','m11','receipts.writeoff','Request and post approved customer write-offs in assigned branches'),
                    ('m18.import.view','m18','import.view','View tenant import batches'),
                    ('m18.import.manage','m18','import.manage','Manage tenant import batches')
                ON CONFLICT ("PermissionCode") DO NOTHING;
                """);

            migrationBuilder.AddColumn<Guid>(
                name: "WriteOffApprovalId",
                table: "m11_receipt",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WriteOffInvoiceId",
                table: "m11_receipt",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WriteOffVoucherId",
                table: "m11_receipt",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_m11_receipt_TenantId_WriteOffApprovalId",
                table: "m11_receipt",
                columns: new[] { "TenantId", "WriteOffApprovalId" });

            migrationBuilder.CreateIndex(
                name: "IX_m11_receipt_TenantId_WriteOffInvoiceId",
                table: "m11_receipt",
                columns: new[] { "TenantId", "WriteOffInvoiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_m11_receipt_TenantId_WriteOffVoucherId",
                table: "m11_receipt",
                columns: new[] { "TenantId", "WriteOffVoucherId" });

            migrationBuilder.AddForeignKey(
                name: "FK_m11_receipt_m02_approval_request_TenantId_WriteOffApprovalId",
                table: "m11_receipt",
                columns: new[] { "TenantId", "WriteOffApprovalId" },
                principalTable: "m02_approval_request",
                principalColumns: new[] { "TenantId", "RequestId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_m11_receipt_m10_invoice_TenantId_WriteOffInvoiceId",
                table: "m11_receipt",
                columns: new[] { "TenantId", "WriteOffInvoiceId" },
                principalTable: "m10_invoice",
                principalColumns: new[] { "TenantId", "InvoiceId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_m11_receipt_m12_voucher_TenantId_WriteOffVoucherId",
                table: "m11_receipt",
                columns: new[] { "TenantId", "WriteOffVoucherId" },
                principalTable: "m12_voucher",
                principalColumns: new[] { "TenantId", "VoucherId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE m11_receipt IN ACCESS EXCLUSIVE MODE;
                DO $guard$
                BEGIN
                    IF EXISTS (SELECT FROM m11_receipt WHERE "WriteOffVoucherId" IS NOT NULL
                        OR "WriteOffApprovalId" IS NOT NULL OR "WriteOffInvoiceId" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Rollback refused: approved write-off references exist';
                    END IF;
                END $guard$;
                """);
            // Catalog compatibility and registered permissions are retained for existing grants.
            migrationBuilder.DropForeignKey(
                name: "FK_m11_receipt_m02_approval_request_TenantId_WriteOffApprovalId",
                table: "m11_receipt");

            migrationBuilder.DropForeignKey(
                name: "FK_m11_receipt_m10_invoice_TenantId_WriteOffInvoiceId",
                table: "m11_receipt");

            migrationBuilder.DropForeignKey(
                name: "FK_m11_receipt_m12_voucher_TenantId_WriteOffVoucherId",
                table: "m11_receipt");

            migrationBuilder.DropIndex(
                name: "IX_m11_receipt_TenantId_WriteOffApprovalId",
                table: "m11_receipt");

            migrationBuilder.DropIndex(
                name: "IX_m11_receipt_TenantId_WriteOffInvoiceId",
                table: "m11_receipt");

            migrationBuilder.DropIndex(
                name: "IX_m11_receipt_TenantId_WriteOffVoucherId",
                table: "m11_receipt");

            migrationBuilder.DropColumn(
                name: "WriteOffApprovalId",
                table: "m11_receipt");

            migrationBuilder.DropColumn(
                name: "WriteOffInvoiceId",
                table: "m11_receipt");

            migrationBuilder.DropColumn(
                name: "WriteOffVoucherId",
                table: "m11_receipt");
        }
    }
}
