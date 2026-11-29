using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <inheritdoc />
    public partial class SeedManageTenantAdministrators : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "PermissionActions",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "Description", "IsActive", "IsDeleted", "Key", "Label", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[] { new Guid("01a2c3e1-5b7d-7c42-9e18-3f6a2d9b0c11"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, "Invite and re-invite a tenant's administrators.", true, false, "manage_tenant_administrators", "Manage Tenant Administrators", new Guid("0194f700-0000-7000-8000-000000000001"), null, null });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Action", "Context", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "IsActive", "IsDeleted", "Key", "Resource", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[] { new Guid("01a22968-42ed-7dae-8b84-7307ad35021f"), "manage_tenant_administrators", "ControlPlane", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Invite and re-invite a tenant's administrators.", true, false, "control_plane.manage_tenant_administrators", "control_plane", new Guid("0194f700-0000-7000-8000-000000000001"), null, null });
            // Host-tenant System Administrators already hold every platform permission directly; extend them with this one.
            migrationBuilder.Sql("""
                INSERT INTO "UserClaims" ("UserId", "ClaimType", "ClaimValue")
                SELECT u."Id", 'permission', 'control_plane.manage_tenant_administrators'
                FROM "Users" u
                WHERE u."TenantId" = '0194f700-0000-7000-8000-000000000001'
                  AND EXISTS (SELECT 1 FROM "UserClaims" c WHERE c."UserId" = u."Id" AND c."ClaimType" = 'permission' AND c."ClaimValue" = 'control_plane.view_tenants')
                  AND NOT EXISTS (SELECT 1 FROM "UserClaims" c WHERE c."UserId" = u."Id" AND c."ClaimType" = 'permission' AND c."ClaimValue" = 'control_plane.manage_tenant_administrators');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "UserClaims" WHERE "ClaimType" = 'permission' AND "ClaimValue" = 'control_plane.manage_tenant_administrators';""");

            migrationBuilder.DeleteData(
                table: "PermissionActions",
                keyColumn: "Id",
                keyValue: new Guid("01a2c3e1-5b7d-7c42-9e18-3f6a2d9b0c11"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a22968-42ed-7dae-8b84-7307ad35021f"));
        }
    }
}
