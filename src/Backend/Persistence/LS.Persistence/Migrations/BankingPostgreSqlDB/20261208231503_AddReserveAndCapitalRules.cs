using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.BankingPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddReserveAndCapitalRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // SACCOs that already saved settings get the same starting values as new ones (BankingSettings).
            migrationBuilder.AddColumn<decimal>(
                name: "CapitalDeductions",
                schema: "banking",
                table: "BankingSettings",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MinimumCoreCapital",
                schema: "banking",
                table: "BankingSettings",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 10000000m);

            migrationBuilder.AddColumn<decimal>(
                name: "MinimumCoreToAssets",
                schema: "banking",
                table: "BankingSettings",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 10m);

            migrationBuilder.AddColumn<decimal>(
                name: "MinimumCoreToDeposits",
                schema: "banking",
                table: "BankingSettings",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 8m);

            migrationBuilder.AddColumn<decimal>(
                name: "MinimumInstitutionalToAssets",
                schema: "banking",
                table: "BankingSettings",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 8m);

            migrationBuilder.AddColumn<decimal>(
                name: "MinimumInstitutionalToCore",
                schema: "banking",
                table: "BankingSettings",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "NonResidentDividendTaxRate",
                schema: "banking",
                table: "BankingSettings",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 15m);

            migrationBuilder.AddColumn<decimal>(
                name: "NonResidentInterestTaxRate",
                schema: "banking",
                table: "BankingSettings",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 15m);

            migrationBuilder.AddColumn<decimal>(
                name: "ReserveTransferRate",
                schema: "banking",
                table: "BankingSettings",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 20m);

            migrationBuilder.CreateTable(
                name: "ReserveTransfers",
                schema: "banking",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", nullable: false, defaultValue: new byte[0])
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReserveTransfers", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReserveTransfers_TenantId_Year_Number",
                schema: "banking",
                table: "ReserveTransfers",
                columns: new[] { "TenantId", "Year", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReserveTransfers",
                schema: "banking");

            migrationBuilder.DropColumn(
                name: "CapitalDeductions",
                schema: "banking",
                table: "BankingSettings");

            migrationBuilder.DropColumn(
                name: "MinimumCoreCapital",
                schema: "banking",
                table: "BankingSettings");

            migrationBuilder.DropColumn(
                name: "MinimumCoreToAssets",
                schema: "banking",
                table: "BankingSettings");

            migrationBuilder.DropColumn(
                name: "MinimumCoreToDeposits",
                schema: "banking",
                table: "BankingSettings");

            migrationBuilder.DropColumn(
                name: "MinimumInstitutionalToAssets",
                schema: "banking",
                table: "BankingSettings");

            migrationBuilder.DropColumn(
                name: "MinimumInstitutionalToCore",
                schema: "banking",
                table: "BankingSettings");

            migrationBuilder.DropColumn(
                name: "NonResidentDividendTaxRate",
                schema: "banking",
                table: "BankingSettings");

            migrationBuilder.DropColumn(
                name: "NonResidentInterestTaxRate",
                schema: "banking",
                table: "BankingSettings");

            migrationBuilder.DropColumn(
                name: "ReserveTransferRate",
                schema: "banking",
                table: "BankingSettings");
        }
    }
}
