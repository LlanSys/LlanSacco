using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.BankingPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddOpeningEntryTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_DepositTransactions_TenantId_Type_Reference",
                schema: "banking",
                table: "DepositTransactions",
                columns: new[] { "TenantId", "Type", "Reference" },
                unique: true,
                filter: "\"Type\" = 'Opening' AND \"Reference\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DepositTransactions_TenantId_Type_Reference",
                schema: "banking",
                table: "DepositTransactions");
        }
    }
}
