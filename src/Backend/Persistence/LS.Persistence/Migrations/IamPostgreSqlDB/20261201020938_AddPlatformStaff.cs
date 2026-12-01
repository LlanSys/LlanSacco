using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddPlatformStaff : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlatformStaffChanges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    ActorId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    Action = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    PreviousPermissionsJson = table.Column<string>(type: "text", nullable: false),
                    CurrentPermissionsJson = table.Column<string>(type: "text", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformStaffChanges", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "PermissionActions",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "Description", "IsActive", "IsDeleted", "Key", "Label", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("01a22f58-ab7b-75ca-a789-36d8c2312b91"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, "View platform staff and their permission history.", true, false, "view_platform_staff", "View Platform Staff", new Guid("0194f700-0000-7000-8000-000000000001"), null, null },
                    { new Guid("01a22f58-ab7b-7e8b-be69-4af68e9d4fea"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, "Invite platform staff and change their platform permissions.", true, false, "manage_platform_staff", "Manage Platform Staff", new Guid("0194f700-0000-7000-8000-000000000001"), null, null }
                });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Action", "Context", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "IsActive", "IsDeleted", "Key", "Resource", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("01a22f58-ab75-7b53-91ba-ec06f9bba6c6"), "view_platform_staff", "ControlPlane", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "View platform staff and their permission history.", true, false, "control_plane.view_platform_staff", "control_plane", new Guid("0194f700-0000-7000-8000-000000000001"), null, null },
                    { new Guid("01a22f58-ab7b-7b95-8d2f-03db34e57d12"), "manage_platform_staff", "ControlPlane", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Invite platform staff and change their platform permissions.", true, false, "control_plane.manage_platform_staff", "control_plane", new Guid("0194f700-0000-7000-8000-000000000001"), null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformStaffChanges_Tenant_User_OccurredAt",
                table: "PlatformStaffChanges",
                columns: new[] { "TenantId", "UserId", "OccurredAt" });
            // Host-tenant System Administrators already hold the platform permissions directly; extend them with these.
            migrationBuilder.Sql("""
                INSERT INTO "UserClaims" ("UserId", "ClaimType", "ClaimValue")
                SELECT u."Id", 'permission', p.key
                FROM "Users" u
                CROSS JOIN unnest(ARRAY['control_plane.view_platform_staff', 'control_plane.manage_platform_staff']) AS p(key)
                WHERE u."TenantId" = '0194f700-0000-7000-8000-000000000001'
                  AND EXISTS (SELECT 1 FROM "UserClaims" c WHERE c."UserId" = u."Id" AND c."ClaimType" = 'permission' AND c."ClaimValue" = 'control_plane.view_tenants')
                  AND NOT EXISTS (SELECT 1 FROM "UserClaims" c WHERE c."UserId" = u."Id" AND c."ClaimType" = 'permission' AND c."ClaimValue" = p.key);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "UserClaims" WHERE "ClaimType" = 'permission' AND "ClaimValue" IN ('control_plane.view_platform_staff', 'control_plane.manage_platform_staff');""");

            migrationBuilder.DropTable(
                name: "PlatformStaffChanges");

            migrationBuilder.DeleteData(
                table: "PermissionActions",
                keyColumn: "Id",
                keyValue: new Guid("01a22f58-ab7b-75ca-a789-36d8c2312b91"));

            migrationBuilder.DeleteData(
                table: "PermissionActions",
                keyColumn: "Id",
                keyValue: new Guid("01a22f58-ab7b-7e8b-be69-4af68e9d4fea"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a22f58-ab75-7b53-91ba-ec06f9bba6c6"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a22f58-ab7b-7b95-8d2f-03db34e57d12"));
        }
    }
}
