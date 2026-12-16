using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <inheritdoc />
    public partial class ReplaceCustomerRoleWithMember : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Each workspace's "Customer (Member)" role becomes "Member" and keeps the people who hold it. The role is for
            // members, not staff, so it loses any permissions an administrator added; nobody gains any.
            migrationBuilder.Sql("""
                -- A workspace's own role already named Member keeps its people and permissions under another name, so that
                -- neither it nor the members' role changes what anyone can do. A current, empty Member role in a workspace
                -- without a Customer role is already what portal access needs, so it stays.
                UPDATE "Roles" r
                SET "Name" = renamed.name, "NormalizedName" = upper(renamed.name), "ConcurrencyStamp" = gen_random_uuid()::text
                FROM (
                    SELECT own."Id" AS id,
                           CASE WHEN EXISTS (SELECT 1 FROM "Roles" taken WHERE taken."TenantId" = own."TenantId" AND taken."NormalizedName" = 'MEMBER (CUSTOM)')
                                THEN 'Member (custom ' || own."Id" || ')' ELSE 'Member (custom)' END AS name
                    FROM "Roles" own
                    WHERE own."NormalizedName" = 'MEMBER'
                      AND (own."IsDeleted"
                           OR EXISTS (SELECT 1 FROM "RoleClaims" claim WHERE claim."RoleId" = own."Id")
                           OR EXISTS (SELECT 1 FROM "Roles" customer WHERE customer."TenantId" = own."TenantId"
                                      AND customer."NormalizedName" = 'CUSTOMER (MEMBER)' AND NOT customer."IsDeleted"))
                ) renamed
                WHERE r."Id" = renamed.id;

                DELETE FROM "RoleClaims" claim USING "Roles" r
                WHERE claim."RoleId" = r."Id" AND r."NormalizedName" = 'CUSTOMER (MEMBER)' AND NOT r."IsDeleted";

                UPDATE "Roles"
                SET "Name" = 'Member', "NormalizedName" = 'MEMBER', "DepartmentId" = NULL, "ConcurrencyStamp" = gen_random_uuid()::text
                WHERE "NormalizedName" = 'CUSTOMER (MEMBER)' AND NOT "IsDeleted";

                -- A workspace that renamed or deleted its Customer role has none to convert, and portal access needs one.
                INSERT INTO "Roles" ("Id", "Name", "NormalizedName", "ConcurrencyStamp", "TenantId", "IsDeleted", "TemplateVersion", "PendingOptionalPermissionKeys")
                SELECT gen_random_uuid()::text, 'Member', 'MEMBER', gen_random_uuid()::text, workspace."TenantId", false, 0, ARRAY[]::text[]
                FROM (SELECT DISTINCT "TenantId" FROM "Roles") workspace
                WHERE NOT EXISTS (SELECT 1 FROM "Roles" r WHERE r."TenantId" = workspace."TenantId" AND r."NormalizedName" = 'MEMBER');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The earlier version looks for "Customer (Member)". Removed permissions do not come back, and a workspace's own
            // role keeps its "Member (custom)" name.
            migrationBuilder.Sql("""
                UPDATE "Roles" r
                SET "Name" = 'Customer (Member)', "NormalizedName" = 'CUSTOMER (MEMBER)', "ConcurrencyStamp" = gen_random_uuid()::text
                WHERE r."NormalizedName" = 'MEMBER'
                  AND NOT EXISTS (SELECT 1 FROM "Roles" old WHERE old."TenantId" = r."TenantId" AND old."NormalizedName" = 'CUSTOMER (MEMBER)');
                """);
        }
    }
}
