using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.HrPostgreSqlDB
{
    /// <inheritdoc />
    public partial class ReplaceDevAdminEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Employees",
                keyColumn: "Id",
                keyValue: new Guid("0194f800-0000-7000-8000-000000000001"),
                column: "Email",
                value: "sysadmin@llansacco.local");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The previous value was a real person's address; rolling back keeps the fictional one.
        }
    }
}
