using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <inheritdoc />
    public partial class ScopeRolesToTenants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "RoleNameIndex",
                table: "Roles");

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "Roles",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Existing roles belong to the host tenant. Any role a user of another tenant holds is copied into that
            // tenant (with its permissions) and the membership is moved to the copy, so no membership crosses tenants.
            migrationBuilder.Sql("""
                UPDATE "Roles" SET "TenantId" = '0194f700-0000-7000-8000-000000000001' WHERE "TenantId" = '00000000-0000-0000-0000-000000000000';

                CREATE TEMP TABLE role_split ON COMMIT DROP AS
                SELECT DISTINCT r."Id" AS old_id, u."TenantId" AS tenant_id, r."NormalizedName" AS normalized_name,
                       NULL::text AS new_id, false AS created
                FROM "UserRoles" ur
                JOIN "Users" u ON u."Id" = ur."UserId"
                JOIN "Roles" r ON r."Id" = ur."RoleId"
                WHERE u."TenantId" <> r."TenantId";

                UPDATE role_split s SET new_id = x."Id"
                FROM "Roles" x WHERE x."TenantId" = s.tenant_id AND x."NormalizedName" = s.normalized_name;
                UPDATE role_split SET new_id = gen_random_uuid()::text, created = true WHERE new_id IS NULL;

                INSERT INTO "Roles" ("Id", "Name", "NormalizedName", "ConcurrencyStamp", "TenantId", "DepartmentId", "IsDeleted", "DeletedAt", "DeletedBy")
                SELECT s.new_id, r."Name", r."NormalizedName", gen_random_uuid()::text, s.tenant_id, r."DepartmentId", r."IsDeleted", r."DeletedAt", r."DeletedBy"
                FROM role_split s JOIN "Roles" r ON r."Id" = s.old_id WHERE s.created;

                INSERT INTO "RoleClaims" ("RoleId", "ClaimType", "ClaimValue")
                SELECT s.new_id, rc."ClaimType", rc."ClaimValue"
                FROM role_split s JOIN "RoleClaims" rc ON rc."RoleId" = s.old_id WHERE s.created;

                UPDATE "UserRoles" ur SET "RoleId" = s.new_id
                FROM "Users" u, role_split s
                WHERE u."Id" = ur."UserId" AND s.old_id = ur."RoleId" AND s.tenant_id = u."TenantId";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Roles_NormalizedName",
                table: "Roles",
                column: "NormalizedName");

            migrationBuilder.CreateIndex(
                name: "UX_Roles_Tenant_Name",
                table: "Roles",
                columns: new[] { "TenantId", "NormalizedName" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Roles copied into other tenants cannot be merged back safely; restoring global roles needs a manual review.
            migrationBuilder.DropIndex(
                name: "IX_Roles_NormalizedName",
                table: "Roles");

            migrationBuilder.DropIndex(
                name: "UX_Roles_Tenant_Name",
                table: "Roles");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "Roles");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "Roles",
                column: "NormalizedName",
                unique: true);
        }
    }
}
