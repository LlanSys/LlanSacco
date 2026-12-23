using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Migrations.IamPostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddLoanReversalPages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "MenuItems",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "DisplayOrder", "Icon", "IsActive", "IsDeleted", "Key", "ParentId", "Placement", "RequiredModule", "RequiredPermissionKey", "RowVersion", "TenantId", "Title", "UpdatedAt", "UpdatedBy", "Url" },
                values: new object[,]
                {
                    { new Guid("01a2a31f-136d-77c9-8d94-2120ccf86056"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "See loan payouts, repayments and recoveries, and reverse mistakes.", 30, "ReceiptLong", true, false, "loan-transactions", new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10801"), "Loans", "loans", "applications.view", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), "Transactions", null, null, "/loans/transactions" },
                    { new Guid("01a2a31f-136e-7838-91d3-2201bab12bb6"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Approve or reject reversals others asked for.", 40, "Undo", true, false, "loan-reversals", new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10801"), "Loans", "loans", null, new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), "Reversal Requests", null, null, "/loans/reversals" }
                });

            migrationBuilder.InsertData(
                table: "PermissionResources",
                columns: new[] { "Id", "ContextKey", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "Description", "IsActive", "IsDeleted", "Key", "Label", "RowVersion", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[] { new Guid("01a2a31f-1380-7a11-8d0c-52c7b9e41f63"), "Loans", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, "Loan disbursements, repayments and recoveries.", true, false, "loans-transactions", "Loan transactions", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Action", "Context", "CreatedAt", "CreatedBy", "DeletedAt", "DeletedBy", "DepartmentId", "Description", "IsActive", "IsDeleted", "Key", "ModuleKey", "Resource", "RowVersion", "TenantId", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("01a2a31f-136e-7ca7-83f9-5d042c3e8ea9"), "reverse.approve", "Loans", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Approve or reject reversals of loan transactions.", true, false, "loans-transactions.reverse.approve", "loans", "loans-transactions", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null },
                    { new Guid("01a2a31f-136e-7d22-997a-e6467bbfbbe5"), "reverse", "Loans", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", null, null, null, "Request reversals of loan disbursements, repayments and recoveries.", true, false, "loans-transactions.reverse", "loans", "loans-transactions", new byte[0], new Guid("0194f700-0000-7000-8000-000000000001"), null, null }
                });

            // No role passes a check by name, so every workspace's administrators get the new permissions here. Without them
            // nobody could reverse a loan transaction, or give either permission to anyone else.
            migrationBuilder.Sql("""
                INSERT INTO "RoleClaims" ("RoleId", "ClaimType", "ClaimValue")
                SELECT administrator."Id", 'permission', added.key
                FROM "Roles" administrator
                CROSS JOIN (VALUES ('loans-transactions.reverse'), ('loans-transactions.reverse.approve')) AS added (key)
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
                DELETE FROM "RoleClaims" WHERE "ClaimType" = 'permission' AND "ClaimValue" IN ('loans-transactions.reverse', 'loans-transactions.reverse.approve');
                DELETE FROM "UserClaims" WHERE "ClaimType" = 'permission' AND "ClaimValue" IN ('loans-transactions.reverse', 'loans-transactions.reverse.approve');
                """);

            migrationBuilder.DeleteData(
                table: "MenuItems",
                keyColumn: "Id",
                keyValue: new Guid("01a2a31f-136d-77c9-8d94-2120ccf86056"));

            migrationBuilder.DeleteData(
                table: "MenuItems",
                keyColumn: "Id",
                keyValue: new Guid("01a2a31f-136e-7838-91d3-2201bab12bb6"));

            migrationBuilder.DeleteData(
                table: "PermissionResources",
                keyColumn: "Id",
                keyValue: new Guid("01a2a31f-1380-7a11-8d0c-52c7b9e41f63"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a2a31f-136e-7ca7-83f9-5d042c3e8ea9"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("01a2a31f-136e-7d22-997a-e6467bbfbbe5"));
        }
    }
}
