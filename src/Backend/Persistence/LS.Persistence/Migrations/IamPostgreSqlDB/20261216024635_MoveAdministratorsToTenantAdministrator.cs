using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <inheritdoc />
    public partial class MoveAdministratorsToTenantAdministrator : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "PermissionActions",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "Description", "IsActive", "IsDeleted", "Key", "Label", "RowVersion", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[] { new Guid("01a27cbb-e6be-7863-bddd-16250c14a32c"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, "Change settings.", true, false, "update", "Update", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null });

            migrationBuilder.InsertData(
                table: "PermissionResources",
                columns: new[] { "Id", "ContextKey", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "Description", "IsActive", "IsDeleted", "Key", "Label", "RowVersion", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[] { new Guid("01a27cbb-e54d-76a0-8792-5cea1c8f56c2"), "Shared", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, "Settings of the whole organisation.", true, false, "tenant-settings", "Organisation settings", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Action", "Context", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "IsActive", "IsDeleted", "Key", "ModuleKey", "Resource", "RowVersion", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("01a27cbb-e0aa-7eb6-af67-633d5302bded"), "view", "Shared", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "View organisation settings.", true, false, "tenant-settings.view", "core", "tenant-settings", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null },
                    { new Guid("01a27cbb-e1f1-7db7-bfa2-9879244f15a4"), "create", "Shared", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Add organisation settings.", true, false, "tenant-settings.create", "core", "tenant-settings", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null },
                    { new Guid("01a27cbb-e323-7189-9786-7e80dfe24c25"), "update", "Shared", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Change organisation settings.", true, false, "tenant-settings.update", "core", "tenant-settings", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null },
                    { new Guid("01a27cbb-e437-7acd-88c8-31c942383b27"), "delete", "Shared", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Remove organisation settings.", true, false, "tenant-settings.delete", "core", "tenant-settings", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null }
                });

            // A menu whose module an administrator has since changed keeps their choice.
            migrationBuilder.Sql("""
                UPDATE "MenuItems" menu
                SET "RequiredModule" = seeded.owner, "RowVersion" = uuid_send(gen_random_uuid())
                FROM (VALUES
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c10402'::uuid, 'showcase', 'payments'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c10601'::uuid, 'core', 'accounting'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c10701'::uuid, 'core', 'membership'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c10801'::uuid, 'core', 'loans'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c10901'::uuid, 'core', 'hr'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c11001'::uuid, 'core', 'banking'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c11002'::uuid, 'core', 'banking'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c11003'::uuid, 'core', 'banking'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c20102'::uuid, 'core', 'hr'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c20103'::uuid, 'core', 'hr'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c20104'::uuid, 'core', 'iam'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c40101'::uuid, 'core', 'accounting'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c40102'::uuid, 'core', 'accounting'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c40103'::uuid, 'core', 'accounting'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c40104'::uuid, 'core', 'accounting'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c40105'::uuid, 'core', 'accounting'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c40106'::uuid, 'core', 'accounting'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c50101'::uuid, 'core', 'membership'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c50102'::uuid, 'core', 'membership'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c60101'::uuid, 'core', 'loans'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c60102'::uuid, 'core', 'loans'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c70101'::uuid, 'core', 'hr'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c70102'::uuid, 'core', 'hr'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c70103'::uuid, 'core', 'checkoff'),
                    ('01a254b2-e043-7863-a2ce-3f5b7d738f32'::uuid, 'core', 'accounting'),
                    ('01a254b2-e043-7d62-8d77-bbaa6cf66998'::uuid, 'core', 'accounting'),
                    ('01a26899-de31-742e-b9f4-60fe10421f16'::uuid, 'core', 'accounting'),
                    ('01a26899-de32-7500-88fe-9cfa74abad79'::uuid, 'core', 'accounting')
                ) seeded(id, earlier, owner)
                WHERE menu."Id" = seeded.id AND menu."RequiredModule" = seeded.earlier;
                """);

            // Until now a workspace's System Administrators passed every permission check. They move to Tenant Administrator,
            // which holds every workspace permission, so that they keep their access once that shortcut goes.
            migrationBuilder.Sql("""
                -- Tenant Administrator gives full access, so a workspace's own role of that name is never taken over: its people
                -- would gain access nobody gave them. The upgrade stops, and someone decides what that role should be called.
                DO $clash$
                DECLARE workspaces text;
                BEGIN
                    SELECT string_agg(DISTINCT own."TenantId"::text, ', ') INTO workspaces
                    FROM "Roles" own
                    WHERE own."NormalizedName" = 'TENANT ADMINISTRATOR' AND NOT own."IsDeleted";

                    IF workspaces IS NOT NULL THEN
                        RAISE EXCEPTION 'Workspaces % have their own role named Tenant Administrator. It will give full access from now on. Rename or delete that role, then upgrade again.', workspaces;
                    END IF;
                END
                $clash$;

                -- A deleted role holds the name but gives nobody access. Its row becomes the standard role, without the people and
                -- permissions it had.
                DELETE FROM "UserRoles" membership USING "Roles" r
                WHERE membership."RoleId" = r."Id" AND r."NormalizedName" = 'TENANT ADMINISTRATOR' AND r."IsDeleted";

                DELETE FROM "RoleClaims" claim USING "Roles" r
                WHERE claim."RoleId" = r."Id" AND r."NormalizedName" = 'TENANT ADMINISTRATOR' AND r."IsDeleted";

                UPDATE "Roles"
                SET "Name" = 'Tenant Administrator', "ModuleKey" = 'iam', "TemplateKey" = 'iam-administrator', "TemplateVersion" = 1,
                    "DepartmentId" = NULL, "IsDeleted" = false, "ConcurrencyStamp" = gen_random_uuid()::text
                WHERE "NormalizedName" = 'TENANT ADMINISTRATOR' AND "IsDeleted";

                INSERT INTO "Roles" ("Id", "Name", "NormalizedName", "ConcurrencyStamp", "TenantId", "IsDeleted", "ModuleKey", "TemplateKey", "TemplateVersion", "PendingOptionalPermissionKeys")
                SELECT gen_random_uuid()::text, 'Tenant Administrator', 'TENANT ADMINISTRATOR', gen_random_uuid()::text, workspace."TenantId", false, 'iam', 'iam-administrator', 1, ARRAY[]::text[]
                FROM (SELECT DISTINCT "TenantId" FROM "Roles") workspace
                WHERE NOT EXISTS (SELECT 1 FROM "Roles" r WHERE r."TenantId" = workspace."TenantId" AND r."NormalizedName" = 'TENANT ADMINISTRATOR');

                -- The built-in permissions are stored once, under the first workspace. Permissions a workspace added have its id.
                INSERT INTO "RoleClaims" ("RoleId", "ClaimType", "ClaimValue")
                SELECT administrator."Id", 'permission', permission."Key"
                FROM "Roles" administrator
                JOIN "Permissions" permission
                    ON permission."ModuleKey" IS NOT NULL
                    OR (permission."TenantId" = administrator."TenantId" AND NOT permission."IsDeleted" AND NOT starts_with(permission."Key", 'control_plane.'))
                WHERE administrator."NormalizedName" = 'TENANT ADMINISTRATOR';

                INSERT INTO "UserRoles" ("UserId", "RoleId")
                SELECT membership."UserId", administrator."Id"
                FROM "UserRoles" membership
                JOIN "Roles" earlier ON earlier."Id" = membership."RoleId" AND earlier."NormalizedName" = 'SYSTEM ADMINISTRATOR' AND NOT earlier."IsDeleted"
                JOIN "Roles" administrator ON administrator."TenantId" = earlier."TenantId" AND administrator."NormalizedName" = 'TENANT ADMINISTRATOR';

                DELETE FROM "UserRoles" membership USING "Roles" earlier
                WHERE earlier."Id" = membership."RoleId" AND earlier."NormalizedName" = 'SYSTEM ADMINISTRATOR' AND NOT earlier."IsDeleted";
                """);

            // Existing roles are linked to the template of the same name. Version 0 says it was never applied: no role gains or
            // loses a permission.
            migrationBuilder.Sql("""
                UPDATE "Roles" r
                SET "ModuleKey" = template.module, "TemplateKey" = template.key, "ConcurrencyStamp" = gen_random_uuid()::text
                FROM (VALUES
                    ('EMPLOYEE (GENERAL)', 'employee', 'core'),
                    ('MEMBERSHIP OFFICER', 'membership-officer', 'membership'),
                    ('COMPLIANCE OFFICER', 'compliance-officer', 'membership'),
                    ('BRANCH MANAGER', 'branch-manager', 'banking'),
                    ('TELLER', 'teller', 'banking'),
                    ('FOSA OFFICER', 'fosa-officer', 'banking'),
                    ('OPERATIONS MANAGER', 'operations-manager', 'banking'),
                    ('TREASURER', 'treasurer', 'banking'),
                    ('BOARD MEMBER', 'board-member', 'banking'),
                    ('CREDIT OFFICER', 'credit-officer', 'loans'),
                    ('CREDIT COMMITTEE MEMBER', 'credit-committee', 'loans'),
                    ('LOAN DISBURSEMENT OFFICER', 'loan-disbursement-officer', 'loans'),
                    ('COLLECTIONS OFFICER', 'collections-officer', 'loans'),
                    ('ACCOUNTANT', 'accountant', 'accounting'),
                    ('FINANCE MANAGER', 'finance-manager', 'accounting'),
                    ('INTERNAL AUDITOR', 'auditor', 'accounting'),
                    ('HR OFFICER', 'hr-officer', 'hr'),
                    ('PAYROLL OFFICER', 'payroll-officer', 'hr'),
                    ('PAYROLL APPROVER', 'payroll-approver', 'hr')
                ) template(name, key, module)
                WHERE r."NormalizedName" = template.name AND r."TemplateKey" IS NULL AND NOT r."IsDeleted";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The earlier version gives full access only to System Administrator.
            migrationBuilder.Sql("""
                INSERT INTO "UserRoles" ("UserId", "RoleId")
                SELECT membership."UserId", earlier."Id"
                FROM "UserRoles" membership
                JOIN "Roles" administrator ON administrator."Id" = membership."RoleId"
                    AND administrator."NormalizedName" = 'TENANT ADMINISTRATOR' AND administrator."TemplateKey" = 'iam-administrator'
                JOIN "Roles" earlier ON earlier."TenantId" = administrator."TenantId" AND earlier."NormalizedName" = 'SYSTEM ADMINISTRATOR' AND NOT earlier."IsDeleted"
                ON CONFLICT DO NOTHING;

                DELETE FROM "Roles" administrator
                WHERE administrator."NormalizedName" = 'TENANT ADMINISTRATOR' AND administrator."TemplateKey" = 'iam-administrator';

                UPDATE "Roles" SET "ModuleKey" = NULL, "TemplateKey" = NULL, "ConcurrencyStamp" = gen_random_uuid()::text
                WHERE "TemplateVersion" = 0 AND "TemplateKey" IS NOT NULL;

                DELETE FROM "RoleClaims" WHERE "ClaimType" = 'permission' AND starts_with(lower("ClaimValue"), 'tenant-settings.');
                DELETE FROM "UserClaims" WHERE "ClaimType" = 'permission' AND starts_with(lower("ClaimValue"), 'tenant-settings.');
                """);

            // A menu whose module an administrator has since changed keeps their choice.
            migrationBuilder.Sql("""
                UPDATE "MenuItems" menu
                SET "RequiredModule" = seeded.earlier, "RowVersion" = uuid_send(gen_random_uuid())
                FROM (VALUES
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c10402'::uuid, 'showcase', 'payments'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c10601'::uuid, 'core', 'accounting'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c10701'::uuid, 'core', 'membership'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c10801'::uuid, 'core', 'loans'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c10901'::uuid, 'core', 'hr'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c11001'::uuid, 'core', 'banking'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c11002'::uuid, 'core', 'banking'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c11003'::uuid, 'core', 'banking'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c20102'::uuid, 'core', 'hr'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c20103'::uuid, 'core', 'hr'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c20104'::uuid, 'core', 'iam'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c40101'::uuid, 'core', 'accounting'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c40102'::uuid, 'core', 'accounting'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c40103'::uuid, 'core', 'accounting'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c40104'::uuid, 'core', 'accounting'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c40105'::uuid, 'core', 'accounting'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c40106'::uuid, 'core', 'accounting'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c50101'::uuid, 'core', 'membership'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c50102'::uuid, 'core', 'membership'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c60101'::uuid, 'core', 'loans'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c60102'::uuid, 'core', 'loans'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c70101'::uuid, 'core', 'hr'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c70102'::uuid, 'core', 'hr'),
                    ('018fd81d-2c94-7ad0-a4a3-f1edb9c70103'::uuid, 'core', 'checkoff'),
                    ('01a254b2-e043-7863-a2ce-3f5b7d738f32'::uuid, 'core', 'accounting'),
                    ('01a254b2-e043-7d62-8d77-bbaa6cf66998'::uuid, 'core', 'accounting'),
                    ('01a26899-de31-742e-b9f4-60fe10421f16'::uuid, 'core', 'accounting'),
                    ('01a26899-de32-7500-88fe-9cfa74abad79'::uuid, 'core', 'accounting')
                ) seeded(id, earlier, owner)
                WHERE menu."Id" = seeded.id AND menu."RequiredModule" = seeded.owner;
                """);

            migrationBuilder.DeleteData(
                table: "PermissionActions",
                keyColumn: "Id",
                keyValue: new Guid("01a27cbb-e6be-7863-bddd-16250c14a32c"));

            migrationBuilder.DeleteData(
                table: "PermissionResources",
                keyColumn: "Id",
                keyValue: new Guid("01a27cbb-e54d-76a0-8792-5cea1c8f56c2"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a27cbb-e0aa-7eb6-af67-633d5302bded"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a27cbb-e1f1-7db7-bfa2-9879244f15a4"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a27cbb-e323-7189-9786-7e80dfe24c25"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a27cbb-e437-7acd-88c8-31c942383b27"));
        }
    }
}
