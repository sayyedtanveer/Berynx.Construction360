using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Berynx.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class P1M07SupplierInvoicePosting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RecordedByUserId",
                table: "m07_supplier_invoice",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubmissionFingerprint",
                table: "m07_supplier_invoice",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConfirmedPurchaseCostsJson",
                table: "m06_sales_order",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MaterialCostEstimateJson",
                table: "m05_quotation_line",
                type: "jsonb",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RecordedByUserId",
                table: "m07_supplier_invoice");

            migrationBuilder.DropColumn(
                name: "SubmissionFingerprint",
                table: "m07_supplier_invoice");

            migrationBuilder.DropColumn(
                name: "ConfirmedPurchaseCostsJson",
                table: "m06_sales_order");

            migrationBuilder.DropColumn(
                name: "MaterialCostEstimateJson",
                table: "m05_quotation_line");
        }
    }
}
