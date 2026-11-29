using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.AccountingPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddLedgerAccountMappings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LedgerAccountMappings",
                schema: "accounting",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Subject = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SubjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    ControlGlAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    InterestGlAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    Description = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: false, defaultValue: new byte[0])
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LedgerAccountMappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LedgerAccountMappings_Accounts_ControlGlAccountId",
                        column: x => x.ControlGlAccountId,
                        principalSchema: "accounting",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LedgerAccountMappings_Accounts_InterestGlAccountId",
                        column: x => x.InterestGlAccountId,
                        principalSchema: "accounting",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LedgerAccountMappings_ControlGlAccountId",
                schema: "accounting",
                table: "LedgerAccountMappings",
                column: "ControlGlAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_LedgerAccountMappings_InterestGlAccountId",
                schema: "accounting",
                table: "LedgerAccountMappings",
                column: "InterestGlAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_LedgerAccountMappings_TenantId_Subject_SubjectId",
                schema: "accounting",
                table: "LedgerAccountMappings",
                columns: new[] { "TenantId", "Subject", "SubjectId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LedgerAccountMappings",
                schema: "accounting");
        }
    }
}
