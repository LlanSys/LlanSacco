using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Features.ControlPlane.DataContext.Migrations.ControlPlanePostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddLoanReversalsToModuleCatalogue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Operators can change these rows, so each update keeps what they chose. A template gains nothing where it no longer
            // does the work the permission belongs to, or where it would then both request and approve reversals.
            migrationBuilder.Sql("""
                UPDATE "ModuleCatalogue"
                SET "PermissionKeys" = "PermissionKeys" || ARRAY['loans-transactions.reverse']::text[], "Version" = "Version" + 1
                WHERE (("Id" = '01a27c39-ee19-735c-87a0-5a78ce4b0d28' AND 'applications.disburse' = ANY ("PermissionKeys"))
                    OR ("Id" = '01a27c39-ee19-7937-a549-a739d7f66987' AND 'repayments.create' = ANY ("PermissionKeys")))
                  AND NOT ("PermissionKeys" || "OptionalPermissionKeys") && ARRAY['loans-transactions.reverse', 'loans-transactions.reverse.approve']::text[];
                UPDATE "ModuleCatalogue"
                SET "OptionalPermissionKeys" = "OptionalPermissionKeys" || ARRAY['loans-transactions.reverse.approve']::text[], "Version" = "Version" + 1
                WHERE "Id" = '01a27c39-ee19-7e53-b958-e9e20829a57c'
                  AND 'transactions.approve' = ANY ("PermissionKeys")
                  AND NOT ("PermissionKeys" || "OptionalPermissionKeys") && ARRAY['loans-transactions.reverse', 'loans-transactions.reverse.approve']::text[];
                """);

            migrationBuilder.InsertData(
                table: "ModuleCatalogue",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "Description", "DisplayOrder", "FeatureFlag", "Icon", "IsActive", "Key", "Kind", "ModuleKey", "OptionalPermissionKeys", "ParentKey", "Path", "PermissionKeys", "Placement", "RoleNames", "RowVersion", "ShowInNavigation", "Title", "UpdatedAt", "UpdatedBy", "Version" },
                values: new object[,]
                {
                    { new Guid("01a2a31f-136d-77c9-8d94-2120ccf86056"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "See loan payouts, repayments and recoveries, and reverse mistakes.", 30, null, "ReceiptLong", true, "loan-transactions", 0, "loans", new string[0], "loans", "/loans/transactions", new[] { "applications.view" }, "Loans", new string[0], new byte[0], true, "Transactions", null, null, 1 },
                    { new Guid("01a2a31f-136e-7838-91d3-2201bab12bb6"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "Approve or reject reversals others asked for.", 40, null, "Undo", true, "loan-reversals", 0, "loans", new string[0], "loans", "/loans/reversals", new string[0], "Loans", new string[0], new byte[0], true, "Reversal Requests", null, null, 1 },
                    { new Guid("01a2a31f-136e-7ca7-83f9-5d042c3e8ea9"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "", 0, null, "Menu", true, "loans-transactions.reverse.approve", 1, "loans", new string[0], null, "", new string[0], "Sidebar", new string[0], new byte[0], false, "Approve or reject reversals of loan transactions.", null, null, 1 },
                    { new Guid("01a2a31f-136e-7d22-997a-e6467bbfbbe5"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "", 0, null, "Menu", true, "loans-transactions.reverse", 1, "loans", new string[0], null, "", new string[0], "Sidebar", new string[0], new byte[0], false, "Request reversals of loan disbursements, repayments and recoveries.", null, null, 1 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2a31f-136d-77c9-8d94-2120ccf86056"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2a31f-136e-7838-91d3-2201bab12bb6"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2a31f-136e-7ca7-83f9-5d042c3e8ea9"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2a31f-136e-7d22-997a-e6467bbfbbe5"));

            migrationBuilder.Sql("""
                UPDATE "ModuleCatalogue"
                SET "PermissionKeys" = array_remove(array_remove("PermissionKeys", 'loans-transactions.reverse'), 'loans-transactions.reverse.approve'),
                    "OptionalPermissionKeys" = array_remove(array_remove("OptionalPermissionKeys", 'loans-transactions.reverse'), 'loans-transactions.reverse.approve'),
                    "Version" = "Version" + 1
                WHERE "Id" IN ('01a27c39-ee19-735c-87a0-5a78ce4b0d28', '01a27c39-ee19-7937-a549-a739d7f66987', '01a27c39-ee19-7e53-b958-e9e20829a57c')
                  AND ("PermissionKeys" || "OptionalPermissionKeys") && ARRAY['loans-transactions.reverse', 'loans-transactions.reverse.approve']::text[];
                """);
        }
    }
}
