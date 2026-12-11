using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Berynx.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class P1DirectSupplierReceipt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SupplierCarrierReference",
                table: "m08_trip",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SupplierPurchaseOrderLineId",
                table: "m08_trip",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "DriverId",
                table: "m08_driver_action",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "DirectSiteTripId",
                table: "m07_goods_receipt",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupplierDeliveryReference",
                table: "m07_goods_receipt",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupplierDeliveryReferenceKey",
                table: "m07_goods_receipt",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_m08_trip_TenantId_SupplierPurchaseOrderLineId_Status",
                table: "m08_trip",
                columns: new[] { "TenantId", "SupplierPurchaseOrderLineId", "Status" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_m08_trip_supplier_transport",
                table: "m08_trip",
                sql: "(\"SupplierPurchaseOrderLineId\" IS NULL AND \"SupplierCarrierReference\" IS NULL) OR (\"SupplierPurchaseOrderLineId\" IS NOT NULL AND NULLIF(btrim(\"SupplierCarrierReference\"), '') IS NOT NULL AND \"VehicleId\" IS NULL AND \"DriverId\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_m07_goods_receipt_TenantId_DirectSiteTripId",
                table: "m07_goods_receipt",
                columns: new[] { "TenantId", "DirectSiteTripId" },
                unique: true,
                filter: "\"DirectSiteTripId\" IS NOT NULL AND \"Status\" <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "IX_m07_goods_receipt_TenantId_SupplierPartyId_SupplierDelivery~",
                table: "m07_goods_receipt",
                columns: new[] { "TenantId", "SupplierPartyId", "SupplierDeliveryReferenceKey" },
                unique: true,
                filter: "\"SupplierDeliveryReferenceKey\" IS NOT NULL AND \"Status\" <> 'Cancelled'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_m07_goods_receipt_direct_site",
                table: "m07_goods_receipt",
                sql: "(\"DirectSiteTripId\" IS NULL AND \"SupplierDeliveryReference\" IS NULL AND \"SupplierDeliveryReferenceKey\" IS NULL) OR (\"DirectSiteTripId\" IS NOT NULL AND \"SiteId\" IS NOT NULL AND NULLIF(btrim(\"SupplierDeliveryReference\"), '') IS NOT NULL AND NULLIF(btrim(\"SupplierDeliveryReferenceKey\"), '') IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_m07_goods_receipt_m08_trip_TenantId_DirectSiteTripId",
                table: "m07_goods_receipt",
                columns: new[] { "TenantId", "DirectSiteTripId" },
                principalTable: "m08_trip",
                principalColumns: new[] { "TenantId", "TripId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_m08_trip_m07_purchase_order_line_TenantId_SupplierPurchaseO~",
                table: "m08_trip",
                columns: new[] { "TenantId", "SupplierPurchaseOrderLineId" },
                principalTable: "m07_purchase_order_line",
                principalColumns: new[] { "TenantId", "PurchaseOrderLineId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $guard$
                BEGIN
                    IF EXISTS (SELECT 1 FROM m08_trip WHERE "SupplierPurchaseOrderLineId" IS NOT NULL)
                        OR EXISTS (SELECT 1 FROM m07_goods_receipt WHERE "DirectSiteTripId" IS NOT NULL)
                        OR EXISTS (SELECT 1 FROM m08_driver_action WHERE "DriverId" IS NULL) THEN
                        RAISE EXCEPTION 'Direct-supply history exists. Roll forward to preserve its audit trail.';
                    END IF;
                END $guard$;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_m07_goods_receipt_m08_trip_TenantId_DirectSiteTripId",
                table: "m07_goods_receipt");

            migrationBuilder.DropForeignKey(
                name: "FK_m08_trip_m07_purchase_order_line_TenantId_SupplierPurchaseO~",
                table: "m08_trip");

            migrationBuilder.DropIndex(
                name: "IX_m08_trip_TenantId_SupplierPurchaseOrderLineId_Status",
                table: "m08_trip");

            migrationBuilder.DropCheckConstraint(
                name: "CK_m08_trip_supplier_transport",
                table: "m08_trip");

            migrationBuilder.DropIndex(
                name: "IX_m07_goods_receipt_TenantId_DirectSiteTripId",
                table: "m07_goods_receipt");

            migrationBuilder.DropIndex(
                name: "IX_m07_goods_receipt_TenantId_SupplierPartyId_SupplierDelivery~",
                table: "m07_goods_receipt");

            migrationBuilder.DropCheckConstraint(
                name: "CK_m07_goods_receipt_direct_site",
                table: "m07_goods_receipt");

            migrationBuilder.DropColumn(
                name: "SupplierCarrierReference",
                table: "m08_trip");

            migrationBuilder.DropColumn(
                name: "SupplierPurchaseOrderLineId",
                table: "m08_trip");

            migrationBuilder.DropColumn(
                name: "DirectSiteTripId",
                table: "m07_goods_receipt");

            migrationBuilder.DropColumn(
                name: "SupplierDeliveryReference",
                table: "m07_goods_receipt");

            migrationBuilder.DropColumn(
                name: "SupplierDeliveryReferenceKey",
                table: "m07_goods_receipt");

            migrationBuilder.AlterColumn<Guid>(
                name: "DriverId",
                table: "m08_driver_action",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
