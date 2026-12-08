using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.BankingPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddBankingSettingsAndCashMovements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Vaults_Name",
                table: "Vaults");

            migrationBuilder.DropIndex(
                name: "IX_TellerTills_TillName",
                table: "TellerTills");

            migrationBuilder.DropIndex(
                name: "IX_FosaAccounts_AccountNumber",
                table: "FosaAccounts");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EffectiveAt",
                schema: "banking",
                table: "SavingsTransactions",
                type: "timestamp with time zone",
                nullable: true);

            // Opening balances earn from the day after the cutover named in their notes, however late they were loaded.
            migrationBuilder.Sql("""
                UPDATE banking."SavingsTransactions"
                SET "EffectiveAt" = ((substring("Notes" from '[0-9]{4}-[0-9]{2}-[0-9]{2}'))::date + 1)::timestamp AT TIME ZONE 'Africa/Nairobi'
                WHERE "Type" = 'Opening' AND "Notes" ~ '^Opening balance at cutover [0-9]{4}-[0-9]{2}-[0-9]{2}';
                """);

            migrationBuilder.CreateTable(
                name: "BankingSettings",
                schema: "banking",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InterestTaxRate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    FinancialYearEndMonth = table.Column<int>(type: "integer", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false, defaultValue: new byte[0])
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankingSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CashMovements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    VaultId = table.Column<Guid>(type: "uuid", nullable: false),
                    TellerTillId = table.Column<Guid>(type: "uuid", nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false, defaultValue: new byte[0])
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashMovements", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_CashMovements_TellerTills_TellerTillId",
                        column: x => x.TellerTillId,
                        principalTable: "TellerTills",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashMovements_Vaults_VaultId",
                        column: x => x.VaultId,
                        principalTable: "Vaults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Vaults_TenantId_Name",
                table: "Vaults",
                columns: new[] { "TenantId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TellerTills_TenantId_TillName",
                table: "TellerTills",
                columns: new[] { "TenantId", "TillName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FosaAccounts_TenantId_AccountNumber",
                table: "FosaAccounts",
                columns: new[] { "TenantId", "AccountNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankingSettings_TenantId",
                schema: "banking",
                table: "BankingSettings",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CashMovements_TellerTillId",
                table: "CashMovements",
                column: "TellerTillId");

            migrationBuilder.CreateIndex(
                name: "IX_CashMovements_VaultId",
                table: "CashMovements",
                column: "VaultId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BankingSettings",
                schema: "banking");

            migrationBuilder.DropTable(
                name: "CashMovements");

            migrationBuilder.DropIndex(
                name: "IX_Vaults_TenantId_Name",
                table: "Vaults");

            migrationBuilder.DropIndex(
                name: "IX_TellerTills_TenantId_TillName",
                table: "TellerTills");

            migrationBuilder.DropIndex(
                name: "IX_FosaAccounts_TenantId_AccountNumber",
                table: "FosaAccounts");

            migrationBuilder.DropColumn(
                name: "EffectiveAt",
                schema: "banking",
                table: "SavingsTransactions");

            migrationBuilder.CreateIndex(
                name: "IX_Vaults_Name",
                table: "Vaults",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TellerTills_TillName",
                table: "TellerTills",
                column: "TillName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FosaAccounts_AccountNumber",
                table: "FosaAccounts",
                column: "AccountNumber",
                unique: true);
        }
    }
}
