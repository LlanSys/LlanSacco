using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.BankingPostgreSqlDB
{
    /// <inheritdoc />
    public partial class TrackDepositInterestInLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "InterestInLedger",
                schema: "banking",
                table: "DepositAccounts",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            // Deposits loaded at cutover had their accrued interest posted by the opening journal. Interest accrued on any
            // other deposit was never posted, so it stays at zero and the next daily run posts it.
            migrationBuilder.Sql("""
                UPDATE banking."DepositAccounts" AS account
                SET "InterestInLedger" = ROUND(account."AccruedInterest", 2)
                WHERE EXISTS (
                    SELECT 1 FROM banking."DepositTransactions" AS opening
                    WHERE opening."DepositAccountId" = account."Id" AND opening."Type" = 'Opening');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "InterestInLedger",
                schema: "banking",
                table: "DepositAccounts");
        }
    }
}
