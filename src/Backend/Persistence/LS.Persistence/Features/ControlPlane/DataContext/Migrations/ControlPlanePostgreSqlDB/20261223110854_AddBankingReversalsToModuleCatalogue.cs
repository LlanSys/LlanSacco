using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Features.ControlPlane.DataContext.Migrations.ControlPlanePostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddBankingReversalsToModuleCatalogue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Operators can change these rows, so each update keeps what they chose. A template gains nothing where it no longer
            // does the work the permission belongs to, or where it would then both request and approve reversals.
            migrationBuilder.Sql("""
                UPDATE "ModuleCatalogue"
                SET "PermissionKeys" = "PermissionKeys" || ARRAY['banking-transactions.reverse']::text[], "Version" = "Version" + 1
                WHERE "Id" IN ('01a27c39-ee19-76b6-81b9-28012b223ffa', '01a27c39-ee19-7d56-a10d-3c6c550b3902')
                  AND 'banking-transactions.post' = ANY ("PermissionKeys")
                  AND NOT ("PermissionKeys" || "OptionalPermissionKeys") && ARRAY['banking-transactions.reverse', 'banking-transactions.reverse.approve']::text[];

                UPDATE "ModuleCatalogue"
                SET "PermissionKeys" = "PermissionKeys" || ARRAY['banking-transactions.reverse.approve']::text[], "Version" = "Version" + 1
                WHERE "Id" IN ('01a27c39-ee19-74e4-aae1-7cbf17b01e3d', '01a27c39-ee19-7519-b991-33b48f519aaf')
                  AND 'teller-tills.manage' = ANY ("PermissionKeys")
                  AND NOT ("PermissionKeys" || "OptionalPermissionKeys") && ARRAY['banking-transactions.reverse', 'banking-transactions.reverse.approve']::text[];
                """);

            migrationBuilder.InsertData(
                table: "ModuleCatalogue",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "Description", "DisplayOrder", "FeatureFlag", "Icon", "IsActive", "Key", "Kind", "ModuleKey", "OptionalPermissionKeys", "ParentKey", "Path", "PermissionKeys", "Placement", "RoleNames", "RowVersion", "ShowInNavigation", "Title", "UpdatedAt", "UpdatedBy", "Version" },
                values: new object[,]
                {
                    { new Guid("01a2a293-b863-7fa3-8266-fc1215c325aa"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "", 0, null, "Menu", true, "banking-transactions.reverse", 1, "banking", new string[0], null, "", new string[0], "Sidebar", new string[0], new byte[0], false, "Request reversals of banking transactions.", null, null, 1 },
                    { new Guid("01a2a293-b864-7036-a301-f90c8a75c05d"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "", 0, null, "Menu", true, "banking-transactions.reverse.approve", 1, "banking", new string[0], null, "", new string[0], "Sidebar", new string[0], new byte[0], false, "Approve or reject reversals of banking transactions.", null, null, 1 },
                    { new Guid("01a2a293-b864-7238-b29b-838a91b6d126"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "Approve or reject reversals others asked for.", 40, null, "Undo", true, "banking-reversals", 0, "banking", new string[0], "banking", "/banking/reversals", new string[0], "Banking", new string[0], new byte[0], true, "Reversal Requests", null, null, 1 },
                    { new Guid("01a2a293-b864-7277-b420-e679760028ea"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "See what Banking has recorded, and reverse mistakes.", 30, null, "ReceiptLong", true, "banking-transactions", 0, "banking", new string[0], "banking", "/banking/transactions", new[] { "banking-accounts.view" }, "Banking", new string[0], new byte[0], true, "Transactions", null, null, 1 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2a293-b863-7fa3-8266-fc1215c325aa"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2a293-b864-7036-a301-f90c8a75c05d"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2a293-b864-7238-b29b-838a91b6d126"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2a293-b864-7277-b420-e679760028ea"));

            migrationBuilder.Sql("""
                UPDATE "ModuleCatalogue"
                SET "PermissionKeys" = array_remove(array_remove("PermissionKeys", 'banking-transactions.reverse'), 'banking-transactions.reverse.approve'),
                    "Version" = "Version" + 1
                WHERE "Id" IN ('01a27c39-ee19-76b6-81b9-28012b223ffa', '01a27c39-ee19-7d56-a10d-3c6c550b3902', '01a27c39-ee19-74e4-aae1-7cbf17b01e3d', '01a27c39-ee19-7519-b991-33b48f519aaf')
                  AND "PermissionKeys" && ARRAY['banking-transactions.reverse', 'banking-transactions.reverse.approve']::text[];
                """);
        }
    }
}
