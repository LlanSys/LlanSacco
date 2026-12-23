using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddJournalApprovalPolicyPages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "MenuItems",
                keyColumn: "Id",
                keyValue: new Guid("01a26899-de32-7500-88fe-9cfa74abad79"),
                column: "RequiredPermissionKey",
                value: null);

            migrationBuilder.InsertData(
                table: "MenuItems",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "DisplayOrder", "Icon", "IsActive", "IsDeleted", "Key", "ParentId", "Placement", "RequiredModule", "RequiredPermissionKey", "RowVersion", "TenantId", "Title", "UpdatedAt", "UpdatedBy", "Url" },
                values: new object[] { new Guid("01a2a22f-7771-705e-a701-b952d51071f7"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Set who must approve journals of each amount.", 28, "Rule", true, false, "accounting-approval-policy", new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10601"), "Accounting", "accounting", "journal-approval-policy.manage", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), "Approval Policy", null, null, "/accounting/approval-policy" });

            migrationBuilder.InsertData(
                table: "PermissionActions",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "Description", "IsActive", "IsDeleted", "Key", "Label", "RowVersion", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[] { new Guid("01a2a22f-776f-77c4-89bd-fa37bb79db52"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, "Approve the applicable operation as a senior approver.", true, false, "approve.senior", "Approve as senior", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null });

            migrationBuilder.InsertData(
                table: "PermissionResources",
                columns: new[] { "Id", "ContextKey", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "Description", "IsActive", "IsDeleted", "Key", "Label", "RowVersion", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[] { new Guid("01a2a22f-776d-7e1f-a636-f50ca8465428"), "Accounting", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, "Journal approval limits and personal ceilings.", true, false, "journal-approval-policy", "Journal approval policy", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Action", "Context", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "IsActive", "IsDeleted", "Key", "ModuleKey", "Resource", "RowVersion", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("01a2a22f-776b-78aa-96a0-bd4b663c0af8"), "manage", "Accounting", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Set journal approval limits and personal ceilings.", true, false, "journal-approval-policy.manage", "accounting", "journal-approval-policy", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null },
                    { new Guid("01a2a22f-776b-7dc6-a923-81df18bb01ec"), "approve.senior", "Accounting", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Approve journals of any amount as a senior approver.", true, false, "transactions.approve.senior", "accounting", "transactions", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null }
                });

            // No role passes a check by name, so every workspace's administrators get the new permissions here. Without them
            // nobody could approve a large journal, set the policy, or give either permission to anyone else.
            migrationBuilder.Sql("""
                INSERT INTO "RoleClaims" ("RoleId", "ClaimType", "ClaimValue")
                SELECT administrator."Id", 'permission', added.key
                FROM "Roles" administrator
                CROSS JOIN (VALUES ('transactions.approve.senior'), ('journal-approval-policy.manage')) AS added (key)
                WHERE administrator."TemplateKey" = 'iam-administrator' AND NOT administrator."IsDeleted"
                  AND NOT EXISTS (
                      SELECT 1 FROM "RoleClaims" held
                      WHERE held."RoleId" = administrator."Id" AND held."ClaimType" = 'permission' AND held."ClaimValue" = added.key);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The permissions are gone in the earlier version, so nobody keeps them.
            migrationBuilder.Sql("""
                DELETE FROM "RoleClaims" WHERE "ClaimType" = 'permission' AND "ClaimValue" IN ('transactions.approve.senior', 'journal-approval-policy.manage');
                DELETE FROM "UserClaims" WHERE "ClaimType" = 'permission' AND "ClaimValue" IN ('transactions.approve.senior', 'journal-approval-policy.manage');
                """);

            migrationBuilder.DeleteData(
                table: "MenuItems",
                keyColumn: "Id",
                keyValue: new Guid("01a2a22f-7771-705e-a701-b952d51071f7"));

            migrationBuilder.DeleteData(
                table: "PermissionActions",
                keyColumn: "Id",
                keyValue: new Guid("01a2a22f-776f-77c4-89bd-fa37bb79db52"));

            migrationBuilder.DeleteData(
                table: "PermissionResources",
                keyColumn: "Id",
                keyValue: new Guid("01a2a22f-776d-7e1f-a636-f50ca8465428"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a2a22f-776b-78aa-96a0-bd4b663c0af8"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a2a22f-776b-7dc6-a923-81df18bb01ec"));

            migrationBuilder.UpdateData(
                table: "MenuItems",
                keyColumn: "Id",
                keyValue: new Guid("01a26899-de32-7500-88fe-9cfa74abad79"),
                column: "RequiredPermissionKey",
                value: "transactions.approve");
        }
    }
}
