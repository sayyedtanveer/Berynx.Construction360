using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Berynx.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class P1M07SupplierSettlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_m07_supplier_payment_allocation_TenantId_SupplierPaymentId_~",
                table: "m07_supplier_payment_allocation");

            migrationBuilder.DropIndex(
                name: "IX_m07_supplier_payment_TenantId_Number",
                table: "m07_supplier_payment");

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "m07_supplier_payment",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RecordedByUserId",
                table: "m07_supplier_payment",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReferenceKey",
                table: "m07_supplier_payment",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReversalJournalId",
                table: "m07_supplier_payment",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubmissionFingerprint",
                table: "m07_supplier_payment",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WithholdingSnapshotJson",
                table: "m07_supplier_payment",
                type: "jsonb",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_m07_supplier_payment_allocation_TenantId_SupplierPaymentId_~",
                table: "m07_supplier_payment_allocation",
                columns: new[] { "TenantId", "SupplierPaymentId", "SupplierInvoiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_m07_supplier_payment_TenantId_BranchId_Number",
                table: "m07_supplier_payment",
                columns: new[] { "TenantId", "BranchId", "Number" },
                unique: true,
                filter: "\"BranchId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_m07_supplier_payment_TenantId_BranchId_PaymentMode_Referenc~",
                table: "m07_supplier_payment",
                columns: new[] { "TenantId", "BranchId", "PaymentMode", "ReferenceKey" },
                unique: true,
                filter: "\"ReferenceKey\" IS NOT NULL AND \"Status\" = 'Posted'");

            migrationBuilder.CreateIndex(
                name: "IX_m07_supplier_payment_TenantId_Number",
                table: "m07_supplier_payment",
                columns: new[] { "TenantId", "Number" },
                unique: true,
                filter: "\"BranchId\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_m07_supplier_payment_allocation_TenantId_SupplierPaymentId_~",
                table: "m07_supplier_payment_allocation");

            migrationBuilder.DropIndex(
                name: "IX_m07_supplier_payment_TenantId_BranchId_Number",
                table: "m07_supplier_payment");

            migrationBuilder.DropIndex(
                name: "IX_m07_supplier_payment_TenantId_BranchId_PaymentMode_Referenc~",
                table: "m07_supplier_payment");

            migrationBuilder.DropIndex(
                name: "IX_m07_supplier_payment_TenantId_Number",
                table: "m07_supplier_payment");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "m07_supplier_payment");

            migrationBuilder.DropColumn(
                name: "RecordedByUserId",
                table: "m07_supplier_payment");

            migrationBuilder.DropColumn(
                name: "ReferenceKey",
                table: "m07_supplier_payment");

            migrationBuilder.DropColumn(
                name: "ReversalJournalId",
                table: "m07_supplier_payment");

            migrationBuilder.DropColumn(
                name: "SubmissionFingerprint",
                table: "m07_supplier_payment");

            migrationBuilder.DropColumn(
                name: "WithholdingSnapshotJson",
                table: "m07_supplier_payment");

            migrationBuilder.CreateIndex(
                name: "IX_m07_supplier_payment_allocation_TenantId_SupplierPaymentId_~",
                table: "m07_supplier_payment_allocation",
                columns: new[] { "TenantId", "SupplierPaymentId", "SupplierInvoiceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_m07_supplier_payment_TenantId_Number",
                table: "m07_supplier_payment",
                columns: new[] { "TenantId", "Number" },
                unique: true);
        }
    }
}
