using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <summary>
    /// Two workspaces may now use the same key for a permission, a menu or a choice of their own. A menu's parent may be a
    /// built-in page, which has no row here, so it is no longer a foreign key.
    /// </summary>
    public partial class ScopeIamKeysToWorkspaces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MenuItems_MenuItems_ParentId",
                table: "MenuItems");

            migrationBuilder.DropIndex(
                name: "UX_Permissions_Key",
                table: "Permissions");

            migrationBuilder.DropIndex(
                name: "UX_PermissionResources_Context_Key",
                table: "PermissionResources");

            migrationBuilder.DropIndex(
                name: "UX_PermissionContexts_Key",
                table: "PermissionContexts");

            migrationBuilder.DropIndex(
                name: "UX_PermissionActions_Key",
                table: "PermissionActions");

            migrationBuilder.DropIndex(
                name: "UX_MenuRoutes_Key",
                table: "MenuRoutes");

            migrationBuilder.DropIndex(
                name: "UX_MenuRoutes_Url",
                table: "MenuRoutes");

            migrationBuilder.DropIndex(
                name: "UX_MenuPlacements_Key",
                table: "MenuPlacements");

            migrationBuilder.DropIndex(
                name: "IX_MenuItems_ParentId",
                table: "MenuItems");

            migrationBuilder.DropIndex(
                name: "UX_MenuItems_Key",
                table: "MenuItems");

            migrationBuilder.DropIndex(
                name: "UX_MenuIcons_Key",
                table: "MenuIcons");

            migrationBuilder.CreateIndex(
                name: "UX_Permissions_Key",
                table: "Permissions",
                columns: new[] { "TenantId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_PermissionResources_Context_Key",
                table: "PermissionResources",
                columns: new[] { "TenantId", "ContextKey", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_PermissionContexts_Key",
                table: "PermissionContexts",
                columns: new[] { "TenantId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_PermissionActions_Key",
                table: "PermissionActions",
                columns: new[] { "TenantId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MenuRoutes_Key",
                table: "MenuRoutes",
                columns: new[] { "TenantId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MenuRoutes_Url",
                table: "MenuRoutes",
                columns: new[] { "TenantId", "Url" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MenuPlacements_Key",
                table: "MenuPlacements",
                columns: new[] { "TenantId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MenuItems_Key",
                table: "MenuItems",
                columns: new[] { "TenantId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MenuIcons_Key",
                table: "MenuIcons",
                columns: new[] { "TenantId", "Key" },
                unique: true);

            // Built-in menus now come from the module catalogue. One an administrator deleted must stay out of sight.
            migrationBuilder.Sql("""
                INSERT INTO "NavigationOverrides" (
                    "Id", "PageKey", "Title", "Icon", "Placement", "ParentId", "DisplayOrder", "UsePlatformDefaults", "IsActive",
                    "RoleNames", "PermissionKeys", "Version", "IsDeleted", "TenantId", "CreatedAt", "CreatedBy", "RowVersion")
                SELECT gen_random_uuid(), menu."Key", menu."Title", menu."Icon", menu."Placement", menu."ParentId", menu."DisplayOrder", FALSE, FALSE,
                    ARRAY[]::text[], ARRAY[]::text[], 1, FALSE, menu."TenantId", now(), 'System', uuid_send(gen_random_uuid())
                FROM "MenuItems" menu
                WHERE menu."IsDeleted" AND menu."CreatedBy" = 'System' AND NOT starts_with(menu."Url", '/control-panel')
                  AND NOT EXISTS (
                      SELECT 1 FROM "NavigationOverrides" change
                      WHERE change."TenantId" = menu."TenantId" AND change."PageKey" = menu."Key" AND NOT change."IsDeleted");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_Permissions_Key",
                table: "Permissions");

            migrationBuilder.DropIndex(
                name: "UX_PermissionResources_Context_Key",
                table: "PermissionResources");

            migrationBuilder.DropIndex(
                name: "UX_PermissionContexts_Key",
                table: "PermissionContexts");

            migrationBuilder.DropIndex(
                name: "UX_PermissionActions_Key",
                table: "PermissionActions");

            migrationBuilder.DropIndex(
                name: "UX_MenuRoutes_Key",
                table: "MenuRoutes");

            migrationBuilder.DropIndex(
                name: "UX_MenuRoutes_Url",
                table: "MenuRoutes");

            migrationBuilder.DropIndex(
                name: "UX_MenuPlacements_Key",
                table: "MenuPlacements");

            migrationBuilder.DropIndex(
                name: "UX_MenuItems_Key",
                table: "MenuItems");

            migrationBuilder.DropIndex(
                name: "UX_MenuIcons_Key",
                table: "MenuIcons");

            migrationBuilder.CreateIndex(
                name: "UX_Permissions_Key",
                table: "Permissions",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_PermissionResources_Context_Key",
                table: "PermissionResources",
                columns: new[] { "ContextKey", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_PermissionContexts_Key",
                table: "PermissionContexts",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_PermissionActions_Key",
                table: "PermissionActions",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MenuRoutes_Key",
                table: "MenuRoutes",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MenuRoutes_Url",
                table: "MenuRoutes",
                column: "Url",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MenuPlacements_Key",
                table: "MenuPlacements",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MenuItems_ParentId",
                table: "MenuItems",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "UX_MenuItems_Key",
                table: "MenuItems",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_MenuIcons_Key",
                table: "MenuIcons",
                column: "Key",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_MenuItems_MenuItems_ParentId",
                table: "MenuItems",
                column: "ParentId",
                principalTable: "MenuItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
