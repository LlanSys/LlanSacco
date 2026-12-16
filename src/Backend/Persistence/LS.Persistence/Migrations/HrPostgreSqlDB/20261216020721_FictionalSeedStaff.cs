using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.HrPostgreSqlDB
{
    /// <inheritdoc />
    public partial class FictionalSeedStaff : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Employees",
                keyColumn: "Id",
                keyValue: new Guid("0194f800-0000-7000-8000-000000000001"),
                columns: new[] { "FirstName", "IdNumber", "LastName", "PhoneNationalNumber", "PhoneNumber" },
                values: new object[] { "Zawadi", "92000001", "Mutiso", "700920001", "+254700920001" });

            migrationBuilder.UpdateData(
                table: "Employees",
                keyColumn: "Id",
                keyValue: new Guid("0194f800-0000-7000-8000-000000000002"),
                columns: new[] { "Email", "FirstName", "IdNumber", "LastName", "PhoneNationalNumber", "PhoneNumber" },
                values: new object[] { "juma.barasa@jamii.example", "Juma", "92000002", "Barasa", "700920002", "+254700920002" });

            migrationBuilder.UpdateData(
                table: "Employees",
                keyColumn: "Id",
                keyValue: new Guid("0194f800-0000-7000-8000-000000000003"),
                columns: new[] { "Email", "FirstName", "IdNumber", "LastName", "PhoneNationalNumber", "PhoneNumber" },
                values: new object[] { "rehema.wafula@jamii.example", "Rehema", "92000003", "Wafula", "700920003", "+254700920003" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The previous values were real personal details; rolling back keeps the made-up ones.
        }
    }
}
