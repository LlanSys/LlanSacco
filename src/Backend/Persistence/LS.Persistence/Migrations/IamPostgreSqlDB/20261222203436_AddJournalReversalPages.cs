using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddJournalReversalPages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "MenuItems",
                keyColumn: "Id",
                keyValue: new Guid("01a26899-de31-742e-b9f4-60fe10421f16"),
                column: "RequiredPermissionKey",
                value: null);

            migrationBuilder.InsertData(
                table: "MenuItems",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "DisplayOrder", "Icon", "IsActive", "IsDeleted", "Key", "ParentId", "Placement", "RequiredModule", "RequiredPermissionKey", "RowVersion", "TenantId", "Title", "UpdatedAt", "UpdatedBy", "Url" },
                values: new object[] { new Guid("01a29f73-b0a6-78e3-985d-bdbfd0506101"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Look up posted journals and reverse the ones staff entered.", 26, "MenuBook", true, false, "accounting-journals", new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10601"), "Accounting", "accounting", "transactions.view", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), "Journals Register", null, null, "/accounting/journals" });

            migrationBuilder.InsertData(
                table: "PermissionActions",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "Description", "IsActive", "IsDeleted", "Key", "Label", "RowVersion", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[] { new Guid("01a29f73-b0a6-705f-b2e0-59e57c979c55"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, "Reverse the applicable operation.", true, false, "reverse", "Reverse", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Action", "Context", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "IsActive", "IsDeleted", "Key", "ModuleKey", "Resource", "RowVersion", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[] { new Guid("01a29f73-b0a5-782b-a0b0-50ec52351667"), "reverse", "Accounting", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Reverse posted journals entered by staff.", true, false, "transactions.reverse", "accounting", "transactions", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null });

            // No role passes a check by name, so every workspace's administrators get the new permission here. Without it
            // they could neither reverse a journal nor give the permission to an accountant.
            migrationBuilder.Sql("""
                INSERT INTO "RoleClaims" ("RoleId", "ClaimType", "ClaimValue")
                SELECT administrator."Id", 'permission', 'transactions.reverse'
                FROM "Roles" administrator
                WHERE administrator."TemplateKey" = 'iam-administrator' AND NOT administrator."IsDeleted"
                  AND NOT EXISTS (
                      SELECT 1 FROM "RoleClaims" held
                      WHERE held."RoleId" = administrator."Id" AND held."ClaimType" = 'permission' AND held."ClaimValue" = 'transactions.reverse');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The permission is gone in the earlier version, so no role keeps it.
            migrationBuilder.Sql("""DELETE FROM "RoleClaims" WHERE "ClaimType" = 'permission' AND "ClaimValue" = 'transactions.reverse';""");

            migrationBuilder.DeleteData(
                table: "MenuItems",
                keyColumn: "Id",
                keyValue: new Guid("01a29f73-b0a6-78e3-985d-bdbfd0506101"));

            migrationBuilder.DeleteData(
                table: "PermissionActions",
                keyColumn: "Id",
                keyValue: new Guid("01a29f73-b0a6-705f-b2e0-59e57c979c55"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a29f73-b0a5-782b-a0b0-50ec52351667"));

            migrationBuilder.UpdateData(
                table: "MenuItems",
                keyColumn: "Id",
                keyValue: new Guid("01a26899-de31-742e-b9f4-60fe10421f16"),
                column: "RequiredPermissionKey",
                value: "transactions.create");
        }
    }
}
