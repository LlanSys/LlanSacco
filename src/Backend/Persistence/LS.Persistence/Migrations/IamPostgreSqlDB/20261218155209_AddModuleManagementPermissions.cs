using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddModuleManagementPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "MenuItems",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "DisplayOrder", "Icon", "IsActive", "IsDeleted", "Key", "ParentId", "Placement", "RequiredModule", "RequiredPermissionKey", "RowVersion", "TenantId", "Title", "UpdatedAt", "UpdatedBy", "Url" },
                values: new object[] { new Guid("01a2d5f0-6a11-7c30-8f41-2b9e7d1c4a06"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Modules, role templates and feature flags.", 30, "Apps", true, false, "control-panel-modules", new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10501"), "ControlPanel", null, "control_plane.view_modules", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), "Modules", null, null, "/control-panel/modules" });

            migrationBuilder.InsertData(
                table: "MenuRoutes",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "Description", "IsActive", "IsDeleted", "Key", "Label", "PlacementKey", "RowVersion", "TenantId", "UpdatedAt", "UpdatedBy", "Url" },
                values: new object[] { new Guid("01a2d5f0-6a11-7c30-8f41-2b9e7d1c4a05"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, "Approved application route.", true, false, "control-panel-modules", "Modules", "ControlPanel", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null, "/control-panel/modules" });

            migrationBuilder.InsertData(
                table: "PermissionActions",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "Description", "IsActive", "IsDeleted", "Key", "Label", "RowVersion", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("01a2d5f0-6a11-7c30-8f41-2b9e7d1c4a03"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, "View the platform's modules and their catalogue.", true, false, "view_modules", "View Modules", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null },
                    { new Guid("01a2d5f0-6a11-7c30-8f41-2b9e7d1c4a04"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, "Change modules, their catalogue, role templates and flags for every workspace.", true, false, "manage_modules", "Manage Modules", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null }
                });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Action", "Context", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "IsActive", "IsDeleted", "Key", "ModuleKey", "Resource", "RowVersion", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("01a2d5f0-6a11-7c30-8f41-2b9e7d1c4a01"), "view_modules", "ControlPlane", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "View the platform's modules and their catalogue.", true, false, "control_plane.view_modules", null, "control_plane", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null },
                    { new Guid("01a2d5f0-6a11-7c30-8f41-2b9e7d1c4a02"), "manage_modules", "ControlPlane", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Change modules, their catalogue, role templates and flags for every workspace.", true, false, "control_plane.manage_modules", null, "control_plane", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null }
                });

            // Staff can only pass on permissions they hold, so the platform administrators who have the staff permission receive
            // both. Everyone whose staff profile now includes viewing modules receives that one.
            migrationBuilder.Sql("""
                INSERT INTO "UserClaims" ("UserId", "ClaimType", "ClaimValue")
                SELECT DISTINCT held."UserId", 'permission', gain.key
                FROM "UserClaims" held
                JOIN "Users" u ON u."Id" = held."UserId" AND u."TenantId" = '0194f700-0000-7000-8000-000000000001'
                JOIN (VALUES
                    ('control_plane.manage_platform_staff', 'control_plane.manage_modules'),
                    ('control_plane.manage_platform_staff', 'control_plane.view_modules'),
                    ('control_plane.manage_tenant_modules', 'control_plane.view_modules'),
                    ('control_plane.manage_tenant_administrators', 'control_plane.view_modules'),
                    ('control_plane.view_platform_staff', 'control_plane.view_modules')) AS gain(source, key) ON gain.source = held."ClaimValue"
                WHERE held."ClaimType" = 'permission'
                  AND NOT EXISTS (SELECT 1 FROM "UserClaims" c WHERE c."UserId" = held."UserId" AND c."ClaimType" = 'permission' AND c."ClaimValue" = gain.key);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "UserClaims" WHERE "ClaimType" = 'permission' AND "ClaimValue" IN ('control_plane.view_modules', 'control_plane.manage_modules');""");

            migrationBuilder.DeleteData(
                table: "MenuItems",
                keyColumn: "Id",
                keyValue: new Guid("01a2d5f0-6a11-7c30-8f41-2b9e7d1c4a06"));

            migrationBuilder.DeleteData(
                table: "MenuRoutes",
                keyColumn: "Id",
                keyValue: new Guid("01a2d5f0-6a11-7c30-8f41-2b9e7d1c4a05"));

            migrationBuilder.DeleteData(
                table: "PermissionActions",
                keyColumn: "Id",
                keyValue: new Guid("01a2d5f0-6a11-7c30-8f41-2b9e7d1c4a03"));

            migrationBuilder.DeleteData(
                table: "PermissionActions",
                keyColumn: "Id",
                keyValue: new Guid("01a2d5f0-6a11-7c30-8f41-2b9e7d1c4a04"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a2d5f0-6a11-7c30-8f41-2b9e7d1c4a01"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a2d5f0-6a11-7c30-8f41-2b9e7d1c4a02"));
        }
    }
}
