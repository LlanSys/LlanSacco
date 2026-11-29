using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.BankingPostgreSqlDB
{
    /// <inheritdoc />
    public partial class ScopeSavingsAccountUniquenessByTenant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SavingsAccounts_MemberId_SavingsProductId",
                schema: "banking",
                table: "SavingsAccounts");

            migrationBuilder.CreateIndex(
                name: "IX_SavingsAccounts_TenantId_MemberId_SavingsProductId",
                schema: "banking",
                table: "SavingsAccounts",
                columns: new[] { "TenantId", "MemberId", "SavingsProductId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SavingsAccounts_TenantId_MemberId_SavingsProductId",
                schema: "banking",
                table: "SavingsAccounts");

            migrationBuilder.CreateIndex(
                name: "IX_SavingsAccounts_MemberId_SavingsProductId",
                schema: "banking",
                table: "SavingsAccounts",
                columns: new[] { "MemberId", "SavingsProductId" },
                unique: true);
        }
    }
}
