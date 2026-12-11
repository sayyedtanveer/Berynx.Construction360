using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Berynx.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class P1M07SupplierOffers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "m07_supplier_offer",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    OfferId = table.Column<Guid>(type: "uuid", nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierPartyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    PlantId = table.Column<Guid>(type: "uuid", nullable: true),
                    PurchaseUnitCode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Rate = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    MinimumQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    LeadTimeDays = table.Column<int>(type: "integer", nullable: true),
                    PaymentTerms = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Discount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Freight = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Loading = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Unloading = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Pumping = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    OtherCharges = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Tax = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    RecoverableTax = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    ServiceArea = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Availability = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Preferred = table.Column<bool>(type: "boolean", nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_m07_supplier_offer", x => new { x.TenantId, x.OfferId });
                    table.CheckConstraint("CK_m07_supplier_offer_base_amounts", "\"Rate\" >= 0 AND \"MinimumQuantity\" >= 0 AND \"LeadTimeDays\" >= 0");
                    table.CheckConstraint("CK_m07_supplier_offer_dates", "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" >= \"EffectiveFrom\"");
                    table.ForeignKey(
                        name: "FK_m07_supplier_offer_m03_party_TenantId_SupplierPartyId",
                        columns: x => new { x.TenantId, x.SupplierPartyId },
                        principalTable: "m03_party",
                        principalColumns: new[] { "TenantId", "PartyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_m07_supplier_offer_m03_plant_TenantId_PlantId",
                        columns: x => new { x.TenantId, x.PlantId },
                        principalTable: "m03_plant",
                        principalColumns: new[] { "TenantId", "PlantId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_m07_supplier_offer_m03_product_TenantId_ProductId",
                        columns: x => new { x.TenantId, x.ProductId },
                        principalTable: "m03_product",
                        principalColumns: new[] { "TenantId", "ProductId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_m07_supplier_offer_m03_unit_TenantId_PurchaseUnitCode",
                        columns: x => new { x.TenantId, x.PurchaseUnitCode },
                        principalTable: "m03_unit",
                        principalColumns: new[] { "TenantId", "UnitCode" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_m07_supplier_offer_TenantId_BranchId_ProductId_SupplierPart~",
                table: "m07_supplier_offer",
                columns: new[] { "TenantId", "BranchId", "ProductId", "SupplierPartyId", "PlantId", "PurchaseUnitCode", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_m07_supplier_offer_TenantId_BranchId_SupplierPartyId_Produc~",
                table: "m07_supplier_offer",
                columns: new[] { "TenantId", "BranchId", "SupplierPartyId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_m07_supplier_offer_TenantId_PlantId",
                table: "m07_supplier_offer",
                columns: new[] { "TenantId", "PlantId" });

            migrationBuilder.CreateIndex(
                name: "IX_m07_supplier_offer_TenantId_ProductId",
                table: "m07_supplier_offer",
                columns: new[] { "TenantId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_m07_supplier_offer_TenantId_PurchaseUnitCode",
                table: "m07_supplier_offer",
                columns: new[] { "TenantId", "PurchaseUnitCode" });

            migrationBuilder.CreateIndex(
                name: "IX_m07_supplier_offer_TenantId_SupplierPartyId",
                table: "m07_supplier_offer",
                columns: new[] { "TenantId", "SupplierPartyId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "m07_supplier_offer");
        }
    }
}
