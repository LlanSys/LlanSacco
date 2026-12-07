using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.AccountingPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddInterestPayableAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                schema: "accounting",
                table: "Accounts",
                columns: new[] { "Id", "AccountCode", "AccountName", "AccountType", "CreatedAt", "CreatedBy", "Description", "IsActive", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[] { new Guid("0194f700-2000-7000-8000-000000002410"), "2410", "Interest Payable to Members", "Liability", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "Savings interest earned by members and not yet paid", true, new Guid("0194f700-0000-7000-8000-000000000001"), null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "accounting",
                table: "Accounts",
                keyColumn: "Id",
                keyValue: new Guid("0194f700-2000-7000-8000-000000002410"));
        }
    }
}
