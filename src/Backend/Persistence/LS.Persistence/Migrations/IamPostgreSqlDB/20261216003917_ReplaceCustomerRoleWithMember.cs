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
                -- Member is for members, not staff, and holds no permissions. A workspace's own role of that name is never taken
                -- over: its people would lose their access. The upgrade stops, and someone decides what that role should be
                -- called. A current, empty Member role in a workspace without a Customer role is already right, so it stays.
                DO $clash$
                DECLARE workspaces text;
                BEGIN
                    SELECT string_agg(DISTINCT own."TenantId"::text, ', ') INTO workspaces
                    FROM "Roles" own
                    WHERE own."NormalizedName" = 'MEMBER' AND NOT own."IsDeleted"
                      AND (EXISTS (SELECT 1 FROM "RoleClaims" claim WHERE claim."RoleId" = own."Id")
                           OR EXISTS (SELECT 1 FROM "Roles" customer WHERE customer."TenantId" = own."TenantId"
                                      AND customer."NormalizedName" = 'CUSTOMER (MEMBER)' AND NOT customer."IsDeleted"));

                    IF workspaces IS NOT NULL THEN
                        RAISE EXCEPTION 'Workspaces % have their own role named Member. It will hold no permissions from now on. Rename or delete that role, then upgrade again.', workspaces;
                    END IF;
                END
                $clash$;

                -- A deleted role holds the name but gives nobody access. Beside a Customer role it goes, so that role can take the
                -- name; otherwise its row becomes the Member role, without the people and permissions it had.
                DELETE FROM "Roles" own USING "Roles" customer
                WHERE own."NormalizedName" = 'MEMBER' AND own."IsDeleted"
                  AND customer."TenantId" = own."TenantId" AND customer."NormalizedName" = 'CUSTOMER (MEMBER)' AND NOT customer."IsDeleted";

                DELETE FROM "UserRoles" membership USING "Roles" r
                WHERE membership."RoleId" = r."Id" AND r."NormalizedName" = 'MEMBER' AND r."IsDeleted";

                DELETE FROM "RoleClaims" claim USING "Roles" r
                WHERE claim."RoleId" = r."Id" AND r."NormalizedName" = 'MEMBER' AND r."IsDeleted";

                UPDATE "Roles"
                SET "Name" = 'Member', "DepartmentId" = NULL, "IsDeleted" = false, "ConcurrencyStamp" = gen_random_uuid()::text
                WHERE "NormalizedName" = 'MEMBER' AND "IsDeleted";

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
            // The earlier version looks for "Customer (Member)". Removed permissions do not come back.
            migrationBuilder.Sql("""
                UPDATE "Roles" r
                SET "Name" = 'Customer (Member)', "NormalizedName" = 'CUSTOMER (MEMBER)', "ConcurrencyStamp" = gen_random_uuid()::text
                WHERE r."NormalizedName" = 'MEMBER'
                  AND NOT EXISTS (SELECT 1 FROM "Roles" old WHERE old."TenantId" = r."TenantId" AND old."NormalizedName" = 'CUSTOMER (MEMBER)');
                """);
        }
    }
}
