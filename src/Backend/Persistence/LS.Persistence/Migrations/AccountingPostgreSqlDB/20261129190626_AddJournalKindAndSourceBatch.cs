using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.AccountingPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddJournalKindAndSourceBatch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Kind",
                schema: "accounting",
                table: "Journals",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Operational");

            migrationBuilder.AddColumn<Guid>(
                name: "SourceBatchId",
                schema: "accounting",
                table: "Journals",
                type: "uuid",
                nullable: true);

            migrationBuilder.UpdateData(
                schema: "accounting",
                table: "Journals",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-9000-7000-8000-000000009000"),
                columns: new[] { "Kind", "SourceBatchId" },
                values: new object[] { "Operational", null });

            migrationBuilder.CreateIndex(
                name: "IX_Journals_TenantId_SourceBatchId",
                schema: "accounting",
                table: "Journals",
                columns: new[] { "TenantId", "SourceBatchId" },
                unique: true,
                filter: "\"SourceBatchId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Journals_TenantId_SourceBatchId",
                schema: "accounting",
                table: "Journals");

            migrationBuilder.DropColumn(
                name: "Kind",
                schema: "accounting",
                table: "Journals");

            migrationBuilder.DropColumn(
                name: "SourceBatchId",
                schema: "accounting",
                table: "Journals");
        }
    }
}
