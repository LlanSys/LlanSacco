using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <inheritdoc />
    public partial class SeedFinancialYearsPage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "MenuItems",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "DisplayOrder", "Icon", "IsActive", "IsDeleted", "Key", "ParentId", "Placement", "RequiredModule", "RequiredPermissionKey", "TenantId", "Title", "UpdatedAt", "UpdatedBy", "Url" },
                values: new object[,]
                {
                    { new Guid("01a254b2-e043-7863-a2ce-3f5b7d738f32"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Compare members' balances with the ledger.", 70, "FactCheck", true, false, "accounting-balance-check", new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10601"), "Accounting", "core", "transactions.view", new Guid("0194f700-0000-7000-8000-000000000001"), "Balance Check", null, null, "/accounting/balance-check" },
                    { new Guid("01a254b2-e043-7d62-8d77-bbaa6cf66998"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Lock finished financial years.", 80, "Lock", true, false, "accounting-financial-years", new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10601"), "Accounting", "core", "transactions.view", new Guid("0194f700-0000-7000-8000-000000000001"), "Financial Years", null, null, "/accounting/financial-years" }
                });

            migrationBuilder.InsertData(
                table: "PermissionResources",
                columns: new[] { "Id", "ContextKey", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "Description", "IsActive", "IsDeleted", "Key", "Label", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[] { new Guid("01a254b2-e042-7410-a5c5-eab6f2d5491c"), "Accounting", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, "Locking finished financial years.", true, false, "financial-years", "Financial years", new Guid("0194f700-0000-7000-8000-000000000001"), null, null });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Action", "Context", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "IsActive", "IsDeleted", "Key", "Resource", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[] { new Guid("01a254b2-e040-7376-93b3-8fdd2176fdf6"), "close", "Accounting", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Lock and reopen financial years.", true, false, "financial-years.close", "financial-years", new Guid("0194f700-0000-7000-8000-000000000001"), null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "MenuItems",
                keyColumn: "Id",
                keyValue: new Guid("01a254b2-e043-7863-a2ce-3f5b7d738f32"));

            migrationBuilder.DeleteData(
                table: "MenuItems",
                keyColumn: "Id",
                keyValue: new Guid("01a254b2-e043-7d62-8d77-bbaa6cf66998"));

            migrationBuilder.DeleteData(
                table: "PermissionResources",
                keyColumn: "Id",
                keyValue: new Guid("01a254b2-e042-7410-a5c5-eab6f2d5491c"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a254b2-e040-7376-93b3-8fdd2176fdf6"));
        }
    }
}
