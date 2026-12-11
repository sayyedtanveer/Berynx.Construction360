using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Berynx.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class P1M11M17M18M19SchemaAlignment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BatchReference",
                table: "m19_quality_sample",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HeatNumber",
                table: "m19_quality_sample",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LotNumber",
                table: "m19_quality_sample",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MaterialGrade",
                table: "m19_quality_sample",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MillCertificateReference",
                table: "m19_quality_sample",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectId",
                table: "m19_quality_criteria",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SiteId",
                table: "m19_quality_criteria",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ClaimedAmount",
                table: "m19_dispute",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CreditNoteId",
                table: "m19_dispute",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReplacementChallanId",
                table: "m19_dispute",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResolutionNotes",
                table: "m19_dispute",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SettledAmount",
                table: "m19_dispute",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "BankDate",
                table: "m11_receipt",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BankReference",
                table: "m11_receipt",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsReconciled",
                table: "m11_receipt",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "WriteOffAt",
                table: "m11_receipt",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WriteOffByUserId",
                table: "m11_receipt",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WriteOffReason",
                table: "m11_receipt",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "WrittenOffAmount",
                table: "m11_receipt",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "m17_campaign",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    TemplateId = table.Column<Guid>(type: "uuid", nullable: true),
                    ScheduledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Channel = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    RecipientCount = table.Column<int>(type: "integer", nullable: false),
                    SentCount = table.Column<int>(type: "integer", nullable: false),
                    FailedCount = table.Column<int>(type: "integer", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_m17_campaign", x => new { x.TenantId, x.CampaignId });
                });

            migrationBuilder.CreateTable(
                name: "m17_campaign_recipient",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientId = table.Column<Guid>(type: "uuid", nullable: false),
                    CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: true),
                    ContactName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    ContactPhone = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    FailureReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_m17_campaign_recipient", x => new { x.TenantId, x.RecipientId });
                });

            migrationBuilder.CreateTable(
                name: "m17_message_template",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    TemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Channel = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    BodyText = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    HeaderText = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    FooterText = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    RejectionReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_m17_message_template", x => new { x.TenantId, x.TemplateId });
                });

            migrationBuilder.CreateTable(
                name: "m18_import_batch",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    ImportType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    RowCount = table.Column<int>(type: "integer", nullable: false),
                    SuccessCount = table.Column<int>(type: "integer", nullable: false),
                    ErrorCount = table.Column<int>(type: "integer", nullable: false),
                    ErrorSummaryJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    IsDryRun = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UndoDeadline = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UndoneAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UndoneByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_m18_import_batch", x => new { x.TenantId, x.BatchId });
                });

            migrationBuilder.CreateIndex(
                name: "IX_m19_quality_criteria_TenantId_SiteId_ProjectId",
                table: "m19_quality_criteria",
                columns: new[] { "TenantId", "SiteId", "ProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_m17_campaign_TenantId_Status",
                table: "m17_campaign",
                columns: new[] { "TenantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_m17_campaign_recipient_TenantId_CampaignId_Status",
                table: "m17_campaign_recipient",
                columns: new[] { "TenantId", "CampaignId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_m17_message_template_TenantId_Name",
                table: "m17_message_template",
                columns: new[] { "TenantId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_m18_import_batch_TenantId_ImportType_CreatedAt",
                table: "m18_import_batch",
                columns: new[] { "TenantId", "ImportType", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "m17_campaign");

            migrationBuilder.DropTable(
                name: "m17_campaign_recipient");

            migrationBuilder.DropTable(
                name: "m17_message_template");

            migrationBuilder.DropTable(
                name: "m18_import_batch");

            migrationBuilder.DropIndex(
                name: "IX_m19_quality_criteria_TenantId_SiteId_ProjectId",
                table: "m19_quality_criteria");

            migrationBuilder.DropColumn(
                name: "BatchReference",
                table: "m19_quality_sample");

            migrationBuilder.DropColumn(
                name: "HeatNumber",
                table: "m19_quality_sample");

            migrationBuilder.DropColumn(
                name: "LotNumber",
                table: "m19_quality_sample");

            migrationBuilder.DropColumn(
                name: "MaterialGrade",
                table: "m19_quality_sample");

            migrationBuilder.DropColumn(
                name: "MillCertificateReference",
                table: "m19_quality_sample");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "m19_quality_criteria");

            migrationBuilder.DropColumn(
                name: "SiteId",
                table: "m19_quality_criteria");

            migrationBuilder.DropColumn(
                name: "ClaimedAmount",
                table: "m19_dispute");

            migrationBuilder.DropColumn(
                name: "CreditNoteId",
                table: "m19_dispute");

            migrationBuilder.DropColumn(
                name: "ReplacementChallanId",
                table: "m19_dispute");

            migrationBuilder.DropColumn(
                name: "ResolutionNotes",
                table: "m19_dispute");

            migrationBuilder.DropColumn(
                name: "SettledAmount",
                table: "m19_dispute");

            migrationBuilder.DropColumn(
                name: "BankDate",
                table: "m11_receipt");

            migrationBuilder.DropColumn(
                name: "BankReference",
                table: "m11_receipt");

            migrationBuilder.DropColumn(
                name: "IsReconciled",
                table: "m11_receipt");

            migrationBuilder.DropColumn(
                name: "WriteOffAt",
                table: "m11_receipt");

            migrationBuilder.DropColumn(
                name: "WriteOffByUserId",
                table: "m11_receipt");

            migrationBuilder.DropColumn(
                name: "WriteOffReason",
                table: "m11_receipt");

            migrationBuilder.DropColumn(
                name: "WrittenOffAmount",
                table: "m11_receipt");
        }
    }
}
