using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <summary>
    /// Administrators lose the shortcut that let them pass every permission check, so their role gets any workspace
    /// permission added since it was created. Checkoff moves from HR &amp; Payroll to the sidebar, because a workspace can
    /// have it without HR.
    /// </summary>
    public partial class GrantAdministratorsEveryPermission : Migration
    {
        private const string CheckoffMenuId = "018fd81d-2c94-7ad0-a4a3-f1edb9c70103";
        private const string HrMenuId = "018fd81d-2c94-7ad0-a4a3-f1edb9c10901";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The built-in permissions are stored once, under the first workspace. Permissions a workspace added have its id.
            migrationBuilder.Sql("""
                INSERT INTO "RoleClaims" ("RoleId", "ClaimType", "ClaimValue")
                SELECT DISTINCT administrator."Id", 'permission', permission."Key"
                FROM "Roles" administrator
                JOIN "Permissions" permission
                    ON permission."ModuleKey" IS NOT NULL
                    OR (permission."TenantId" = administrator."TenantId" AND NOT permission."IsDeleted" AND NOT starts_with(permission."Key", 'control_plane.'))
                WHERE administrator."TemplateKey" = 'iam-administrator' AND NOT administrator."IsDeleted"
                  AND NOT EXISTS (
                      SELECT 1 FROM "RoleClaims" held
                      WHERE held."RoleId" = administrator."Id" AND held."ClaimType" = 'permission' AND held."ClaimValue" = permission."Key");
                """);

            // An entry an administrator has since moved keeps its place.
            migrationBuilder.Sql($"""
                UPDATE "MenuItems"
                SET "ParentId" = NULL, "Placement" = 'Sidebar', "DisplayOrder" = 25, "RowVersion" = uuid_send(gen_random_uuid())
                WHERE "Id" = '{CheckoffMenuId}' AND "ParentId" = '{HrMenuId}' AND "Placement" = 'Hr' AND "DisplayOrder" = 30;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The granted permissions stay: the earlier version lets administrators use every one of them anyway.
            migrationBuilder.Sql($"""
                UPDATE "MenuItems"
                SET "ParentId" = '{HrMenuId}', "Placement" = 'Hr', "DisplayOrder" = 30, "RowVersion" = uuid_send(gen_random_uuid())
                WHERE "Id" = '{CheckoffMenuId}' AND "ParentId" IS NULL AND "Placement" = 'Sidebar' AND "DisplayOrder" = 25;
                """);
        }
    }
}
