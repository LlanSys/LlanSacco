using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Features.Shared.DataContext.Migrations.SharedPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddPaymentReceipt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PaymentRecords_CustomerReference",
                table: "PaymentRecords");

            migrationBuilder.AddColumn<string>(
                name: "ProviderReceipt",
                table: "PaymentRecords",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            // Payments recorded straight from a C2B confirmation kept the receipt number in both of these columns.
            migrationBuilder.Sql(
                """
                UPDATE "PaymentRecords"
                SET "ProviderReceipt" = "IdempotencyKey"
                WHERE "Provider" = 'Mpesa' AND "ProviderReference" = "IdempotencyKey"
                    AND NOT "IsDeleted" AND length("IdempotencyKey") <= 50;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_ProviderReceipt",
                table: "PaymentRecords",
                column: "ProviderReceipt",
                unique: true,
                filter: "\"ProviderReceipt\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_TenantId_CustomerReference",
                table: "PaymentRecords",
                columns: new[] { "TenantId", "CustomerReference" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PaymentRecords_ProviderReceipt",
                table: "PaymentRecords");

            migrationBuilder.DropIndex(
                name: "IX_PaymentRecords_TenantId_CustomerReference",
                table: "PaymentRecords");

            migrationBuilder.DropColumn(
                name: "ProviderReceipt",
                table: "PaymentRecords");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_CustomerReference",
                table: "PaymentRecords",
                column: "CustomerReference",
                unique: true);
        }
    }
}
