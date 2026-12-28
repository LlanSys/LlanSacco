using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.CheckOffPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddCheckoffReversals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EmployerPayments_TenantId_EmployerId_Reference",
                schema: "checkoff",
                table: "EmployerPayments");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReversedAt",
                schema: "checkoff",
                table: "EmployerPayments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ReversedAmount",
                schema: "checkoff",
                table: "CheckoffStagingRows",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<List<string>>(
                name: "Posters",
                schema: "checkoff",
                table: "CheckoffBatches",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            // Only the last person who posted a batch was kept before.
            migrationBuilder.Sql("""
                UPDATE checkoff."CheckoffBatches" SET "Posters" = ARRAY["PostedBy"]::text[] WHERE "PostedBy" IS NOT NULL;
                ALTER TABLE checkoff."CheckoffBatches" ALTER COLUMN "Posters" DROP DEFAULT;
                """);

            migrationBuilder.CreateTable(
                name: "CheckoffReversals",
                schema: "checkoff",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EmployerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CheckoffBatchId = table.Column<Guid>(type: "uuid", nullable: true),
                    EmployerPaymentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Reason = table.Column<string>(type: "character varying(350)", maxLength: 350, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DecidedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecisionReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckoffReversals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CheckoffReversals_CheckoffBatches_CheckoffBatchId",
                        column: x => x.CheckoffBatchId,
                        principalSchema: "checkoff",
                        principalTable: "CheckoffBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CheckoffReversals_EmployerPayments_EmployerPaymentId",
                        column: x => x.EmployerPaymentId,
                        principalSchema: "checkoff",
                        principalTable: "EmployerPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CheckoffReversals_Employers_EmployerId",
                        column: x => x.EmployerId,
                        principalSchema: "checkoff",
                        principalTable: "Employers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CheckoffReversalLines",
                schema: "checkoff",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CheckoffReversalId = table.Column<Guid>(type: "uuid", nullable: false),
                    CheckoffStagingRowId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ReversedAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Problem = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckoffReversalLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CheckoffReversalLines_CheckoffReversals_CheckoffReversalId",
                        column: x => x.CheckoffReversalId,
                        principalSchema: "checkoff",
                        principalTable: "CheckoffReversals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CheckoffReversalLines_CheckoffStagingRows_CheckoffStagingRo~",
                        column: x => x.CheckoffStagingRowId,
                        principalSchema: "checkoff",
                        principalTable: "CheckoffStagingRows",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmployerPayments_TenantId_EmployerId_Reference",
                schema: "checkoff",
                table: "EmployerPayments",
                columns: new[] { "TenantId", "EmployerId", "Reference" },
                unique: true,
                filter: "\"ReversedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CheckoffReversalLines_CheckoffReversalId",
                schema: "checkoff",
                table: "CheckoffReversalLines",
                column: "CheckoffReversalId");

            migrationBuilder.CreateIndex(
                name: "IX_CheckoffReversalLines_CheckoffStagingRowId",
                schema: "checkoff",
                table: "CheckoffReversalLines",
                column: "CheckoffStagingRowId");

            migrationBuilder.CreateIndex(
                name: "IX_CheckoffReversalLines_TenantId_CheckoffStagingRowId",
                schema: "checkoff",
                table: "CheckoffReversalLines",
                columns: new[] { "TenantId", "CheckoffStagingRowId" },
                unique: true,
                filter: "\"Status\" NOT IN ('Refused', 'Dropped')");

            migrationBuilder.CreateIndex(
                name: "IX_CheckoffReversals_CheckoffBatchId",
                schema: "checkoff",
                table: "CheckoffReversals",
                column: "CheckoffBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_CheckoffReversals_EmployerId",
                schema: "checkoff",
                table: "CheckoffReversals",
                column: "EmployerId");

            migrationBuilder.CreateIndex(
                name: "IX_CheckoffReversals_EmployerPaymentId",
                schema: "checkoff",
                table: "CheckoffReversals",
                column: "EmployerPaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_CheckoffReversals_TenantId_EmployerPaymentId",
                schema: "checkoff",
                table: "CheckoffReversals",
                columns: new[] { "TenantId", "EmployerPaymentId" },
                unique: true,
                filter: "\"EmployerPaymentId\" IS NOT NULL AND \"Status\" IN ('Pending', 'Completed')");

            migrationBuilder.CreateIndex(
                name: "IX_CheckoffReversals_TenantId_Status_CreatedAt",
                schema: "checkoff",
                table: "CheckoffReversals",
                columns: new[] { "TenantId", "Status", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The earlier version would count what was reversed as still owed or paid.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM checkoff."CheckoffStagingRows" WHERE "ReversedAmount" <> 0)
                        OR EXISTS (SELECT 1 FROM checkoff."EmployerPayments" WHERE "ReversedAt" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Some deductions or employer payments were reversed, which the earlier version cannot show. Keep this version, or restore the backup taken before the upgrade.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropTable(
                name: "CheckoffReversalLines",
                schema: "checkoff");

            migrationBuilder.DropTable(
                name: "CheckoffReversals",
                schema: "checkoff");

            migrationBuilder.DropIndex(
                name: "IX_EmployerPayments_TenantId_EmployerId_Reference",
                schema: "checkoff",
                table: "EmployerPayments");

            migrationBuilder.DropColumn(
                name: "ReversedAt",
                schema: "checkoff",
                table: "EmployerPayments");

            migrationBuilder.DropColumn(
                name: "ReversedAmount",
                schema: "checkoff",
                table: "CheckoffStagingRows");

            migrationBuilder.DropColumn(
                name: "Posters",
                schema: "checkoff",
                table: "CheckoffBatches");

            migrationBuilder.CreateIndex(
                name: "IX_EmployerPayments_TenantId_EmployerId_Reference",
                schema: "checkoff",
                table: "EmployerPayments",
                columns: new[] { "TenantId", "EmployerId", "Reference" },
                unique: true);
        }
    }
}
