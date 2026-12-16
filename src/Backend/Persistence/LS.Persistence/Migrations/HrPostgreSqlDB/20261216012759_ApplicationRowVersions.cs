using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.HrPostgreSqlDB
{
    /// <inheritdoc />
    public partial class ApplicationRowVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Departments",
                keyColumn: "Id",
                keyValue: new Guid("0194f800-0000-7000-8000-000000000100"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "Departments",
                keyColumn: "Id",
                keyValue: new Guid("0194f800-0000-7000-8000-000000000200"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "Departments",
                keyColumn: "Id",
                keyValue: new Guid("0194f800-0000-7000-8000-000000000300"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "Departments",
                keyColumn: "Id",
                keyValue: new Guid("0194f800-0000-7000-8000-000000000400"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "Departments",
                keyColumn: "Id",
                keyValue: new Guid("0194f800-0000-7000-8000-000000000500"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "Employees",
                keyColumn: "Id",
                keyValue: new Guid("0194f800-0000-7000-8000-000000000001"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "Employees",
                keyColumn: "Id",
                keyValue: new Guid("0194f800-0000-7000-8000-000000000002"),
                column: "RowVersion",
                value: new byte[0]);

            migrationBuilder.UpdateData(
                table: "Employees",
                keyColumn: "Id",
                keyValue: new Guid("0194f800-0000-7000-8000-000000000003"),
                column: "RowVersion",
                value: new byte[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
