using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <summary>
    /// The Banking section asked for <c>banking-products.view</c>, which hid it, and the teller desk in it, from tellers.
    /// Sections now follow the pages the user can open. A permission an administrator chose for the entry is kept.
    /// </summary>
    public partial class ShowBankingToItsUsers : Migration
    {
        private const string BankingMenuId = "018fd81d-2c94-7ad0-a4a3-f1edb9c11001";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql($"""
                UPDATE "MenuItems" SET "RequiredPermissionKey" = NULL
                WHERE "Id" = '{BankingMenuId}' AND "RequiredPermissionKey" = 'banking-products.view';
                """);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql($"""
                UPDATE "MenuItems" SET "RequiredPermissionKey" = 'banking-products.view'
                WHERE "Id" = '{BankingMenuId}' AND "RequiredPermissionKey" IS NULL;
                """);
    }
}
