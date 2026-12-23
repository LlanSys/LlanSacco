using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.AccountingPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddJournalReversal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The Reversed status is gone: nothing ever set it, and the application can no longer read it.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM accounting."Journals" WHERE "Status" = 'Reversed') THEN
                        RAISE EXCEPTION 'Some journals have the status Reversed, which this version no longer has. Find out how they were set before upgrading.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropIndex(
                name: "IX_Journals_TenantId_Status",
                schema: "accounting",
                table: "Journals");

            migrationBuilder.AddColumn<Guid>(
                name: "ReversalOfJournalId",
                schema: "accounting",
                table: "Journals",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceModule",
                schema: "accounting",
                table: "Journals",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.UpdateData(
                schema: "accounting",
                table: "Journals",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-9000-7000-8000-000000009000"),
                columns: new[] { "Kind", "ReversalOfJournalId", "SourceModule" },
                values: new object[] { "Opening", null, null });

            // Records where existing system postings came from, by the exact references and descriptions each area writes.
            // Journals that match neither stay without a module.
            migrationBuilder.Sql("""
                UPDATE accounting."Journals"
                SET "SourceModule" = 'banking'
                WHERE "Status" = 'Posted' AND "Kind" = 'Operational' AND "ReviewedBy" IS NULL
                  AND "ReferenceNumber" ~ '^(SAV-[A-Z]+|DEP-[A-Z]+|SHR-PUR|DIV-[A-Z]+|FOSA|CASH|TILL|RES)-[0-9a-f]{32}$';

                UPDATE accounting."Journals"
                SET "SourceModule" = 'loans'
                WHERE "Status" = 'Posted' AND "Kind" = 'Operational' AND "ReviewedBy" IS NULL
                  AND ("Description" ~ '^Loan (Disbursement|Repayment) for Application [0-9a-f-]{36}$'
                       OR "Description" = 'Approved guarantor principal recovery');
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Journals_ReversalOfJournalId",
                schema: "accounting",
                table: "Journals",
                column: "ReversalOfJournalId");

            migrationBuilder.CreateIndex(
                name: "IX_Journals_TenantId_ReversalOfJournalId",
                schema: "accounting",
                table: "Journals",
                columns: new[] { "TenantId", "ReversalOfJournalId" },
                unique: true,
                filter: "\"ReversalOfJournalId\" IS NOT NULL AND \"Status\" NOT IN ('Rejected', 'Withdrawn')");

            migrationBuilder.CreateIndex(
                name: "IX_Journals_TenantId_Status_TransactionDate",
                schema: "accounting",
                table: "Journals",
                columns: new[] { "TenantId", "Status", "TransactionDate" });

            migrationBuilder.AddForeignKey(
                name: "FK_Journals_Journals_ReversalOfJournalId",
                schema: "accounting",
                table: "Journals",
                column: "ReversalOfJournalId",
                principalSchema: "accounting",
                principalTable: "Journals",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Journals_Journals_ReversalOfJournalId",
                schema: "accounting",
                table: "Journals");

            migrationBuilder.DropIndex(
                name: "IX_Journals_ReversalOfJournalId",
                schema: "accounting",
                table: "Journals");

            migrationBuilder.DropIndex(
                name: "IX_Journals_TenantId_ReversalOfJournalId",
                schema: "accounting",
                table: "Journals");

            migrationBuilder.DropIndex(
                name: "IX_Journals_TenantId_Status_TransactionDate",
                schema: "accounting",
                table: "Journals");

            migrationBuilder.DropColumn(
                name: "ReversalOfJournalId",
                schema: "accounting",
                table: "Journals");

            migrationBuilder.DropColumn(
                name: "SourceModule",
                schema: "accounting",
                table: "Journals");

            migrationBuilder.UpdateData(
                schema: "accounting",
                table: "Journals",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-9000-7000-8000-000000009000"),
                column: "Kind",
                value: "Operational");

            migrationBuilder.CreateIndex(
                name: "IX_Journals_TenantId_Status",
                schema: "accounting",
                table: "Journals",
                columns: new[] { "TenantId", "Status" });
        }
    }
}
