using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddSignInDirectoriesPage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "MenuItems",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "DisplayOrder", "Icon", "IsActive", "IsDeleted", "Key", "ParentId", "Placement", "RequiredModule", "RequiredPermissionKey", "TenantId", "Title", "UpdatedAt", "UpdatedBy", "Url" },
                values: new object[] { new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0b01"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Microsoft directories and Google domains your staff can sign in from.", 65, "LockPerson", true, false, "admin-sign-in", new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10201"), "AdminCenter", "iam", "sign_in.view", new Guid("0194f700-0000-7000-8000-000000000001"), "Sign-In Directories", null, null, "/admin/sign-in" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "MenuItems",
                keyColumn: "Id",
                keyValue: new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0b01"));
        }
    }
}
