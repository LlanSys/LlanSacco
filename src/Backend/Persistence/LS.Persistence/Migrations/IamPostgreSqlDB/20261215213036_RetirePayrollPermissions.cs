using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <inheritdoc />
    public partial class RetirePayrollPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // No endpoint checks these two permissions: payroll uses hr.payroll.*. Remove them from the roles and users that
            // still hold them, because a role holding an unknown permission cannot be saved. Nobody is given hr.payroll.*
            // instead, since that would be new access. Down does not bring the removed claims back.
            migrationBuilder.Sql("""
                DELETE FROM "RoleClaims" WHERE "ClaimType" = 'permission' AND lower("ClaimValue") IN ('payroll.view', 'payroll.manage');
                DELETE FROM "UserClaims" WHERE "ClaimType" = 'permission' AND lower("ClaimValue") IN ('payroll.view', 'payroll.manage');
                """);

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10405"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10406"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Action", "Context", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "IsActive", "IsDeleted", "Key", "ModuleKey", "Resource", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10405"), "view", "HR", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "View payroll runs.", true, false, "payroll.view", "hr", "payroll", new Guid("0194f700-0000-7000-8000-000000000001"), null, null },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10406"), "manage", "HR", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Run and close payroll periods.", true, false, "payroll.manage", "hr", "payroll", new Guid("0194f700-0000-7000-8000-000000000001"), null, null }
                });
        }
    }
}
