using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Features.ControlPlane.DataContext.Migrations.ControlPlanePostgreSqlDB
{
    /// <inheritdoc />
    public partial class AssignModulesToExistingWorkspaces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "ModuleCatalogue",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DisplayOrder", "FeatureFlag", "Icon", "IsActive", "Key", "Kind", "ModuleKey", "OptionalPermissionKeys", "ParentKey", "Path", "PermissionKeys", "Placement", "RoleNames", "RowVersion", "ShowInNavigation", "Title", "UpdatedAt", "UpdatedBy", "Version" },
                values: new object[,]
                {
                    { new Guid("01a27cbb-e0aa-7eb6-af67-633d5302bded"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "tenant-settings.view", 1, "core", new string[0], null, "", new string[0], "Sidebar", new string[0], new byte[0], false, "View organisation settings.", null, null, 1 },
                    { new Guid("01a27cbb-e1f1-7db7-bfa2-9879244f15a4"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "tenant-settings.create", 1, "core", new string[0], null, "", new string[0], "Sidebar", new string[0], new byte[0], false, "Add organisation settings.", null, null, 1 },
                    { new Guid("01a27cbb-e323-7189-9786-7e80dfe24c25"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "tenant-settings.update", 1, "core", new string[0], null, "", new string[0], "Sidebar", new string[0], new byte[0], false, "Change organisation settings.", null, null, 1 },
                    { new Guid("01a27cbb-e437-7acd-88c8-31c942383b27"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "tenant-settings.delete", 1, "core", new string[0], null, "", new string[0], "Sidebar", new string[0], new byte[0], false, "Remove organisation settings.", null, null, 1 }
                });

            // Until now every workspace could use every module, whatever it was assigned. Each existing workspace gets them all,
            // so nobody loses anything when assignments start to count; operators then remove what a workspace should not have.
            // An end date that is still to come stays.
            migrationBuilder.Sql("""
                UPDATE "TenantModules"
                SET "IsActive" = true,
                    "ExpiresAt" = CASE WHEN "ExpiresAt" > now() THEN "ExpiresAt" END,
                    "UpdatedAt" = now(),
                    "UpdatedBy" = 'migration:assign-modules',
                    "RowVersion" = uuid_send(gen_random_uuid())
                WHERE "ModuleKey" IN (SELECT key FROM (VALUES ('core'), ('iam'), ('accounting'), ('membership'), ('banking'), ('loans'), ('checkoff'), ('hr'), ('cutover'), ('payments'), ('showcase')) module(key))
                  AND (NOT "IsActive" OR "ExpiresAt" <= now());

                INSERT INTO "TenantModules" ("Id", "TenantId", "ModuleKey", "IsActive", "CreatedAt", "CreatedBy", "RowVersion")
                SELECT gen_random_uuid(), tenant."Id", module.key, true, now(), 'migration:assign-modules', uuid_send(gen_random_uuid())
                FROM "Tenants" tenant
                CROSS JOIN (VALUES ('core'), ('iam'), ('accounting'), ('membership'), ('banking'), ('loans'), ('checkoff'), ('hr'), ('cutover'), ('payments'), ('showcase')) module(key)
                WHERE NOT EXISTS (SELECT 1 FROM "TenantModules" assigned WHERE assigned."TenantId" = tenant."Id" AND assigned."ModuleKey" = module.key);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Assignments this migration switched back on stay on: the earlier version lets every workspace use every module.
            migrationBuilder.Sql("""DELETE FROM "TenantModules" WHERE "CreatedBy" = 'migration:assign-modules';""");

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27cbb-e0aa-7eb6-af67-633d5302bded"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27cbb-e1f1-7db7-bfa2-9879244f15a4"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27cbb-e323-7189-9786-7e80dfe24c25"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27cbb-e437-7acd-88c8-31c942383b27"));
        }
    }
}
