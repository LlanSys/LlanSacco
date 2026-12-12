using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.AccountingPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddJournalApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                schema: "accounting",
                table: "Journals",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAt",
                schema: "accounting",
                table: "Journals",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedBy",
                schema: "accounting",
                table: "Journals",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.UpdateData(
                schema: "accounting",
                table: "Journals",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-9000-7000-8000-000000009000"),
                columns: new[] { "RejectionReason", "ReviewedAt", "ReviewedBy" },
                values: new object[] { null, null, null });

            migrationBuilder.CreateIndex(
                name: "IX_Journals_TenantId_Status",
                schema: "accounting",
                table: "Journals",
                columns: new[] { "TenantId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Journals_TenantId_Status",
                schema: "accounting",
                table: "Journals");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                schema: "accounting",
                table: "Journals");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                schema: "accounting",
                table: "Journals");

            migrationBuilder.DropColumn(
                name: "ReviewedBy",
                schema: "accounting",
                table: "Journals");
        }
    }
}
