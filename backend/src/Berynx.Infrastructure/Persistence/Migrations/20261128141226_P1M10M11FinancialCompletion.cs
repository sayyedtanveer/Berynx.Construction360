using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Berynx.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class P1M10M11FinancialCompletion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AdvanceRefundedAmount",
                table: "m11_receipt",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "CancellationReason",
                table: "m11_receipt",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CancelledAt",
                table: "m11_receipt",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ChequeBouncedAt",
                table: "m11_receipt",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ChequeClearedAt",
                table: "m11_receipt",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ChequeDepositedAt",
                table: "m11_receipt",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChequeStatus",
                table: "m11_receipt",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BillingModeSnapshot",
                table: "m10_invoice",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ChargesTaxableAmount",
                table: "m10_invoice",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "IrnCancelReason",
                table: "m10_invoice",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "IrnCancelledAt",
                table: "m10_invoice",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlaceOfSupplyOverrideReason",
                table: "m10_invoice",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TcsOverridden",
                table: "m10_invoice",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "TcsOverrideReason",
                table: "m10_invoice",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TcsPriorFySalesSnapshot",
                table: "m10_invoice",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "BillingMode",
                table: "m03_party",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TcsApplicable",
                table: "m03_party",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "TcsExemptionReference",
                table: "m03_party",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "TcsExemptionValidUntil",
                table: "m03_party",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "m10_invoice_charge",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceChargeId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceTripId = table.Column<Guid>(type: "uuid", nullable: true),
                    SourceOrderChargeId = table.Column<Guid>(type: "uuid", nullable: true),
                    ChargeTypeId = table.Column<Guid>(type: "uuid", nullable: true),
                    ChargeCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Description = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                    SacCode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    TaxableAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxPercent = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: false),
                    CgstAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    SgstAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    IgstAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    IsWaived = table.Column<bool>(type: "boolean", nullable: false),
                    WaiverReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    OverrideReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    TaxSnapshotJson = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_m10_invoice_charge", x => new { x.TenantId, x.InvoiceChargeId });
                    table.CheckConstraint("CK_m10_invoice_charge_amounts", "\"TaxableAmount\" >= 0 AND \"TaxPercent\" >= 0 AND \"TotalAmount\" >= 0");
                    table.ForeignKey(
                        name: "FK_m10_invoice_charge_m10_invoice_TenantId_InvoiceId",
                        columns: x => new { x.TenantId, x.InvoiceId },
                        principalTable: "m10_invoice",
                        principalColumns: new[] { "TenantId", "InvoiceId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "m11_note",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    NoteId = table.Column<Guid>(type: "uuid", nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerPartyId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    NoteType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Number = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    NoteDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ReasonCategory = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    TaxTreatment = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    TaxableAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxPercent = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: false),
                    CgstAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    SgstAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    IgstAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    RoundOffAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    VoucherId = table.Column<Guid>(type: "uuid", nullable: true),
                    IdempotencyKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PostedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PostedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CancelledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CancellationReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_m11_note", x => new { x.TenantId, x.NoteId });
                    table.CheckConstraint("CK_m11_note_amounts", "\"TaxableAmount\" > 0 AND \"TaxPercent\" >= 0 AND \"TotalAmount\" > 0");
                    table.ForeignKey(
                        name: "FK_m11_note_m03_party_TenantId_CustomerPartyId",
                        columns: x => new { x.TenantId, x.CustomerPartyId },
                        principalTable: "m03_party",
                        principalColumns: new[] { "TenantId", "PartyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_m11_note_m10_invoice_TenantId_InvoiceId",
                        columns: x => new { x.TenantId, x.InvoiceId },
                        principalTable: "m10_invoice",
                        principalColumns: new[] { "TenantId", "InvoiceId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_m11_note_m12_voucher_TenantId_VoucherId",
                        columns: x => new { x.TenantId, x.VoucherId },
                        principalTable: "m12_voucher",
                        principalColumns: new[] { "TenantId", "VoucherId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "m11_note_event",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    NoteId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    DetailJson = table.Column<string>(type: "jsonb", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_m11_note_event", x => new { x.TenantId, x.EventId });
                    table.ForeignKey(
                        name: "FK_m11_note_event_m11_note_TenantId_NoteId",
                        columns: x => new { x.TenantId, x.NoteId },
                        principalTable: "m11_note",
                        principalColumns: new[] { "TenantId", "NoteId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_m10_invoice_charge_TenantId_InvoiceId",
                table: "m10_invoice_charge",
                columns: new[] { "TenantId", "InvoiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_m11_note_TenantId_CustomerPartyId_NoteDate_Status",
                table: "m11_note",
                columns: new[] { "TenantId", "CustomerPartyId", "NoteDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_m11_note_TenantId_IdempotencyKey",
                table: "m11_note",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_m11_note_TenantId_InvoiceId",
                table: "m11_note",
                columns: new[] { "TenantId", "InvoiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_m11_note_TenantId_VoucherId",
                table: "m11_note",
                columns: new[] { "TenantId", "VoucherId" });

            migrationBuilder.CreateIndex(
                name: "IX_m11_note_event_TenantId_NoteId_OccurredAt",
                table: "m11_note_event",
                columns: new[] { "TenantId", "NoteId", "OccurredAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "m10_invoice_charge");

            migrationBuilder.DropTable(
                name: "m11_note_event");

            migrationBuilder.DropTable(
                name: "m11_note");

            migrationBuilder.DropColumn(
                name: "AdvanceRefundedAmount",
                table: "m11_receipt");

            migrationBuilder.DropColumn(
                name: "CancellationReason",
                table: "m11_receipt");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "m11_receipt");

            migrationBuilder.DropColumn(
                name: "ChequeBouncedAt",
                table: "m11_receipt");

            migrationBuilder.DropColumn(
                name: "ChequeClearedAt",
                table: "m11_receipt");

            migrationBuilder.DropColumn(
                name: "ChequeDepositedAt",
                table: "m11_receipt");

            migrationBuilder.DropColumn(
                name: "ChequeStatus",
                table: "m11_receipt");

            migrationBuilder.DropColumn(
                name: "BillingModeSnapshot",
                table: "m10_invoice");

            migrationBuilder.DropColumn(
                name: "ChargesTaxableAmount",
                table: "m10_invoice");

            migrationBuilder.DropColumn(
                name: "IrnCancelReason",
                table: "m10_invoice");

            migrationBuilder.DropColumn(
                name: "IrnCancelledAt",
                table: "m10_invoice");

            migrationBuilder.DropColumn(
                name: "PlaceOfSupplyOverrideReason",
                table: "m10_invoice");

            migrationBuilder.DropColumn(
                name: "TcsOverridden",
                table: "m10_invoice");

            migrationBuilder.DropColumn(
                name: "TcsOverrideReason",
                table: "m10_invoice");

            migrationBuilder.DropColumn(
                name: "TcsPriorFySalesSnapshot",
                table: "m10_invoice");

            migrationBuilder.DropColumn(
                name: "BillingMode",
                table: "m03_party");

            migrationBuilder.DropColumn(
                name: "TcsApplicable",
                table: "m03_party");

            migrationBuilder.DropColumn(
                name: "TcsExemptionReference",
                table: "m03_party");

            migrationBuilder.DropColumn(
                name: "TcsExemptionValidUntil",
                table: "m03_party");
        }
    }
}
