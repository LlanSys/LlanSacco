using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddBankingReversalPages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "MenuItems",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "DisplayOrder", "Icon", "IsActive", "IsDeleted", "Key", "ParentId", "Placement", "RequiredModule", "RequiredPermissionKey", "RowVersion", "TenantId", "Title", "UpdatedAt", "UpdatedBy", "Url" },
                values: new object[,]
                {
                    { new Guid("01a2a293-b864-7238-b29b-838a91b6d126"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Approve or reject reversals others asked for.", 40, "Undo", true, false, "banking-reversals", new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c11001"), "Banking", "banking", null, new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), "Reversal Requests", null, null, "/banking/reversals" },
                    { new Guid("01a2a293-b864-7277-b420-e679760028ea"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "See what Banking has recorded, and reverse mistakes.", 30, "ReceiptLong", true, false, "banking-transactions", new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c11001"), "Banking", "banking", "banking-accounts.view", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), "Transactions", null, null, "/banking/transactions" }
                });

            migrationBuilder.InsertData(
                table: "PermissionActions",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "Description", "IsActive", "IsDeleted", "Key", "Label", "RowVersion", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[] { new Guid("01a2a293-b864-7c75-a9f3-4757c60383fd"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, "Approve reversals of the applicable operation.", true, false, "reverse.approve", "Approve reversals", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Action", "Context", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "IsActive", "IsDeleted", "Key", "ModuleKey", "Resource", "RowVersion", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("01a2a293-b863-7fa3-8266-fc1215c325aa"), "reverse", "Banking", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Request reversals of banking transactions.", true, false, "banking-transactions.reverse", "banking", "banking-transactions", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null },
                    { new Guid("01a2a293-b864-7036-a301-f90c8a75c05d"), "reverse.approve", "Banking", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Approve or reject reversals of banking transactions.", true, false, "banking-transactions.reverse.approve", "banking", "banking-transactions", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null }
                });

            // No role passes a check by name, so every workspace's administrators get the new permissions here. Without them
            // nobody could reverse a transaction, or give either permission to anyone else.
            migrationBuilder.Sql("""
                INSERT INTO "RoleClaims" ("RoleId", "ClaimType", "ClaimValue")
                SELECT administrator."Id", 'permission', added.key
                FROM "Roles" administrator
                CROSS JOIN (VALUES ('banking-transactions.reverse'), ('banking-transactions.reverse.approve')) AS added (key)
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
                DELETE FROM "RoleClaims" WHERE "ClaimType" = 'permission' AND "ClaimValue" IN ('banking-transactions.reverse', 'banking-transactions.reverse.approve');
                DELETE FROM "UserClaims" WHERE "ClaimType" = 'permission' AND "ClaimValue" IN ('banking-transactions.reverse', 'banking-transactions.reverse.approve');
                """);

            migrationBuilder.DeleteData(
                table: "MenuItems",
                keyColumn: "Id",
                keyValue: new Guid("01a2a293-b864-7238-b29b-838a91b6d126"));

            migrationBuilder.DeleteData(
                table: "MenuItems",
                keyColumn: "Id",
                keyValue: new Guid("01a2a293-b864-7277-b420-e679760028ea"));

            migrationBuilder.DeleteData(
                table: "PermissionActions",
                keyColumn: "Id",
                keyValue: new Guid("01a2a293-b864-7c75-a9f3-4757c60383fd"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a2a293-b863-7fa3-8266-fc1215c325aa"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a2a293-b864-7036-a301-f90c8a75c05d"));
        }
    }
}
