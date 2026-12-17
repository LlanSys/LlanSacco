using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Features.ControlPlane.DataContext.Migrations.ControlPlanePostgreSqlDB
{
    /// <summary>
    /// Modules are enforced from here on, and a workspace without core and iam could not be used. Workspaces created since
    /// modules were introduced were given none.
    /// </summary>
    public partial class AssignEssentialModules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c70103"),
                columns: new[] { "DisplayOrder", "ParentKey", "Placement" },
                values: new object[] { 25, null, "Sidebar" });

            migrationBuilder.Sql("""
                UPDATE "TenantModules"
                SET "IsActive" = true, "ExpiresAt" = NULL, "UpdatedAt" = now(), "UpdatedBy" = 'migration:essential-modules',
                    "RowVersion" = uuid_send(gen_random_uuid())
                WHERE "ModuleKey" IN ('core', 'iam') AND (NOT "IsActive" OR "ExpiresAt" IS NOT NULL);

                INSERT INTO "TenantModules" ("Id", "TenantId", "ModuleKey", "IsActive", "CreatedAt", "CreatedBy", "RowVersion")
                SELECT gen_random_uuid(), tenant."Id", module.key, true, now(), 'migration:essential-modules', uuid_send(gen_random_uuid())
                FROM "Tenants" tenant
                CROSS JOIN (VALUES ('core'), ('iam')) module(key)
                WHERE NOT EXISTS (SELECT 1 FROM "TenantModules" assigned WHERE assigned."TenantId" = tenant."Id" AND assigned."ModuleKey" = module.key);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c70103"),
                columns: new[] { "DisplayOrder", "ParentKey", "Placement" },
                values: new object[] { 30, "hr", "Hr" });

            // The assignments stay: a workspace needs both modules in the earlier version too.
        }
    }
}
