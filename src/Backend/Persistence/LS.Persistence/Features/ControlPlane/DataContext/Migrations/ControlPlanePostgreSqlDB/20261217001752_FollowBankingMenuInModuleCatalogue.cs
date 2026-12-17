using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Features.ControlPlane.DataContext.Migrations.ControlPlanePostgreSqlDB
{
    /// <inheritdoc />
    public partial class FollowBankingMenuInModuleCatalogue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c11001"),
                column: "PermissionKeys",
                value: new string[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c11001"),
                column: "PermissionKeys",
                value: new[] { "banking-products.view" });
        }
    }
}
