using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.AccountingPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddJournalApprovalPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ApprovalPolicyVersionId",
                schema: "accounting",
                table: "Journals",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RequiredApprovals",
                schema: "accounting",
                table: "Journals",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RequiredSeniorApprovals",
                schema: "accounting",
                table: "Journals",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ApproverCeilings",
                schema: "accounting",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    MaxAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    EffectiveFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RevokedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false, defaultValue: new byte[0])
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApproverCeilings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "JournalApprovalPolicyVersions",
                schema: "accounting",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    EffectiveFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    BranchScoped = table.Column<bool>(type: "boolean", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false, defaultValue: new byte[0])
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JournalApprovalPolicyVersions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "JournalApprovals",
                schema: "accounting",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    JournalId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApproverId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CountedAsSenior = table.Column<bool>(type: "boolean", nullable: false),
                    ApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false, defaultValue: new byte[0])
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JournalApprovals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JournalApprovals_Journals_JournalId",
                        column: x => x.JournalId,
                        principalSchema: "accounting",
                        principalTable: "Journals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "JournalApprovalBands",
                schema: "accounting",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PolicyVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    UpTo = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    RequiredApprovals = table.Column<int>(type: "integer", nullable: false),
                    RequiredSeniorApprovals = table.Column<int>(type: "integer", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false, defaultValue: new byte[0])
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JournalApprovalBands", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JournalApprovalBands_JournalApprovalPolicyVersions_PolicyVe~",
                        column: x => x.PolicyVersionId,
                        principalSchema: "accounting",
                        principalTable: "JournalApprovalPolicyVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                schema: "accounting",
                table: "Journals",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-9000-7000-8000-000000009000"),
                columns: new[] { "ApprovalPolicyVersionId", "RequiredApprovals", "RequiredSeniorApprovals" },
                values: new object[] { null, null, null });

            migrationBuilder.CreateIndex(
                name: "IX_Journals_ApprovalPolicyVersionId",
                schema: "accounting",
                table: "Journals",
                column: "ApprovalPolicyVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ApproverCeilings_TenantId_UserId",
                schema: "accounting",
                table: "ApproverCeilings",
                columns: new[] { "TenantId", "UserId" },
                unique: true,
                filter: "\"RevokedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_JournalApprovalBands_PolicyVersionId",
                schema: "accounting",
                table: "JournalApprovalBands",
                column: "PolicyVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalApprovalPolicyVersions_TenantId_Version",
                schema: "accounting",
                table: "JournalApprovalPolicyVersions",
                columns: new[] { "TenantId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JournalApprovals_JournalId_ApproverId",
                schema: "accounting",
                table: "JournalApprovals",
                columns: new[] { "JournalId", "ApproverId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Journals_JournalApprovalPolicyVersions_ApprovalPolicyVersio~",
                schema: "accounting",
                table: "Journals",
                column: "ApprovalPolicyVersionId",
                principalSchema: "accounting",
                principalTable: "JournalApprovalPolicyVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Journals staff entered before the policy existed needed one approval from anyone, and those still waiting keep
            // that rule. Past approvals become records, because reversing a journal and naming its approvers now read those.
            migrationBuilder.Sql("""
                UPDATE accounting."Journals"
                SET "RequiredApprovals" = 1, "RequiredSeniorApprovals" = 0
                WHERE "ReviewedBy" IS NOT NULL OR "Status" IN ('PendingApproval', 'Rejected', 'Withdrawn');

                INSERT INTO accounting."JournalApprovals"
                    ("Id", "JournalId", "ApproverId", "CountedAsSenior", "ApprovedAt", "TenantId", "CreatedAt", "CreatedBy", "RowVersion")
                SELECT gen_random_uuid(), "Id", "ReviewedBy", false, COALESCE("ReviewedAt", "UpdatedAt", "CreatedAt"), "TenantId",
                    COALESCE("ReviewedAt", "UpdatedAt", "CreatedAt"), "ReviewedBy", ''::bytea
                FROM accounting."Journals"
                WHERE "Status" = 'Posted' AND "ReviewedBy" IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Journals_JournalApprovalPolicyVersions_ApprovalPolicyVersio~",
                schema: "accounting",
                table: "Journals");

            migrationBuilder.DropTable(
                name: "ApproverCeilings",
                schema: "accounting");

            migrationBuilder.DropTable(
                name: "JournalApprovalBands",
                schema: "accounting");

            migrationBuilder.DropTable(
                name: "JournalApprovals",
                schema: "accounting");

            migrationBuilder.DropTable(
                name: "JournalApprovalPolicyVersions",
                schema: "accounting");

            migrationBuilder.DropIndex(
                name: "IX_Journals_ApprovalPolicyVersionId",
                schema: "accounting",
                table: "Journals");

            migrationBuilder.DropColumn(
                name: "ApprovalPolicyVersionId",
                schema: "accounting",
                table: "Journals");

            migrationBuilder.DropColumn(
                name: "RequiredApprovals",
                schema: "accounting",
                table: "Journals");

            migrationBuilder.DropColumn(
                name: "RequiredSeniorApprovals",
                schema: "accounting",
                table: "Journals");
        }
    }
}
