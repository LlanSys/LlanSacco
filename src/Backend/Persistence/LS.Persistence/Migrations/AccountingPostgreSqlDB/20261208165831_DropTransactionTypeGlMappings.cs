using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Migrations.AccountingPostgreSqlDB
{
    /// <inheritdoc />
    public partial class DropTransactionTypeGlMappings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TransactionTypeGlMappings",
                schema: "accounting");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TransactionTypeGlMappings",
                schema: "accounting",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CreditExplicitGlAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    DebitExplicitGlAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    FeeExplicitGlAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    CreditSideSource = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    DebitSideSource = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    FeeSideSource = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: false, defaultValue: new byte[0]),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    TransactionTypeCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransactionTypeGlMappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TransactionTypeGlMappings_Accounts_CreditExplicitGlAccountId",
                        column: x => x.CreditExplicitGlAccountId,
                        principalSchema: "accounting",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TransactionTypeGlMappings_Accounts_DebitExplicitGlAccountId",
                        column: x => x.DebitExplicitGlAccountId,
                        principalSchema: "accounting",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TransactionTypeGlMappings_Accounts_FeeExplicitGlAccountId",
                        column: x => x.FeeExplicitGlAccountId,
                        principalSchema: "accounting",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "accounting",
                table: "TransactionTypeGlMappings",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "CreditExplicitGlAccountId", "CreditSideSource", "DebitExplicitGlAccountId", "DebitSideSource", "Description", "FeeExplicitGlAccountId", "FeeSideSource", "TenantId", "TransactionTypeCode", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("0194f700-6000-7000-8000-000000006001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, "CHANNEL_ACCOUNT", null, "PRODUCT_ACCOUNT", "Loan Disbursement Mapping", new Guid("0194f700-4000-7000-8000-000000004110"), "EXPLICIT_GL", new Guid("0194f700-0000-7000-8000-000000000001"), "LOAN_DISBURSEMENT", null, null },
                    { new Guid("0194f700-6000-7000-8000-000000006002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, "PRODUCT_ACCOUNT", null, "CHANNEL_ACCOUNT", "Loan Repayment Mapping", new Guid("0194f700-4000-7000-8000-000000004200"), "EXPLICIT_GL", new Guid("0194f700-0000-7000-8000-000000000001"), "LOAN_REPAYMENT", null, null },
                    { new Guid("0194f700-6000-7000-8000-000000006003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", new Guid("0194f700-3000-7000-8000-000000003000"), "EXPLICIT_GL", null, "CHANNEL_ACCOUNT", "Share Purchase Mapping", new Guid("0194f700-4000-7000-8000-000000004100"), "EXPLICIT_GL", new Guid("0194f700-0000-7000-8000-000000000001"), "SHARE_PURCHASE", null, null },
                    { new Guid("0194f700-6000-7000-8000-000000006004"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, "PRODUCT_ACCOUNT", null, "CHANNEL_ACCOUNT", "Member Deposit Mapping", new Guid("0194f700-4000-7000-8000-000000004100"), "EXPLICIT_GL", new Guid("0194f700-0000-7000-8000-000000000001"), "MEMBER_DEPOSIT", null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_TransactionTypeGlMappings_CreditExplicitGlAccountId",
                schema: "accounting",
                table: "TransactionTypeGlMappings",
                column: "CreditExplicitGlAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_TransactionTypeGlMappings_DebitExplicitGlAccountId",
                schema: "accounting",
                table: "TransactionTypeGlMappings",
                column: "DebitExplicitGlAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_TransactionTypeGlMappings_FeeExplicitGlAccountId",
                schema: "accounting",
                table: "TransactionTypeGlMappings",
                column: "FeeExplicitGlAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_TransactionTypeGlMappings_TenantId_TransactionTypeCode",
                schema: "accounting",
                table: "TransactionTypeGlMappings",
                columns: new[] { "TenantId", "TransactionTypeCode" },
                unique: true);
        }
    }
}
