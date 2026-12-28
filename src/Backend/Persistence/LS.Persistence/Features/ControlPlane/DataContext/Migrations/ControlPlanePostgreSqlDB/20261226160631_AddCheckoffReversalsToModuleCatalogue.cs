using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Features.ControlPlane.DataContext.Migrations.ControlPlanePostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddCheckoffReversalsToModuleCatalogue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Operators can change these rows, so each update keeps what they chose. A template gains nothing where it no longer
            // does the work the permission belongs to, or where it would then both request and approve reversals.
            migrationBuilder.Sql("""
                UPDATE "ModuleCatalogue"
                SET "OptionalPermissionKeys" = "OptionalPermissionKeys" || ARRAY['checkoff.reverse']::text[], "Version" = "Version" + 1
                WHERE "Id" = '01a27c39-ee19-7c99-81ba-c7aed5503da0'
                  AND 'transactions.reverse' = ANY ("PermissionKeys")
                  AND NOT ("PermissionKeys" || "OptionalPermissionKeys") && ARRAY['checkoff.reverse', 'checkoff.reverse.approve']::text[];
                UPDATE "ModuleCatalogue"
                SET "OptionalPermissionKeys" = "OptionalPermissionKeys" || ARRAY['checkoff.reverse.approve']::text[], "Version" = "Version" + 1
                WHERE "Id" = '01a27c39-ee19-7e53-b958-e9e20829a57c'
                  AND 'transactions.approve' = ANY ("PermissionKeys")
                  AND NOT ("PermissionKeys" || "OptionalPermissionKeys") && ARRAY['checkoff.reverse', 'checkoff.reverse.approve']::text[];
                """);

            migrationBuilder.InsertData(
                table: "ModuleCatalogue",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "Description", "DisplayOrder", "FeatureFlag", "Icon", "IsActive", "Key", "Kind", "ModuleKey", "OptionalPermissionKeys", "ParentKey", "Path", "PermissionKeys", "Placement", "RoleNames", "RowVersion", "ShowInNavigation", "Title", "UpdatedAt", "UpdatedBy", "Version" },
                values: new object[,]
                {
                    { new Guid("01a2b317-6d59-71cb-890c-545b4cb441ff"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "", 0, null, "Menu", true, "checkoff.reverse", 1, "checkoff", new string[0], null, "", new string[0], "Sidebar", new string[0], new byte[0], false, "Request reversals of posted deductions and employer payments.", null, null, 1 },
                    { new Guid("01a2b317-6d5a-7031-9084-e07e2c4e9a60"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "Approve or reject reversals others asked for.", 20, null, "Undo", true, "checkoff-reversals", 0, "checkoff", new string[0], "hr-checkoff", "/checkoff/reversals", new string[0], "Checkoff", new string[0], new byte[0], true, "Reversal Requests", null, null, 1 },
                    { new Guid("01a2b317-6d5a-75f1-8092-17a1d9676e21"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "", 0, null, "Menu", true, "checkoff.reverse.approve", 1, "checkoff", new string[0], null, "", new string[0], "Sidebar", new string[0], new byte[0], false, "Approve or reject reversals of deductions and employer payments.", null, null, 1 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2b317-6d59-71cb-890c-545b4cb441ff"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2b317-6d5a-7031-9084-e07e2c4e9a60"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2b317-6d5a-75f1-8092-17a1d9676e21"));

            migrationBuilder.Sql("""
                UPDATE "ModuleCatalogue"
                SET "PermissionKeys" = array_remove(array_remove("PermissionKeys", 'checkoff.reverse'), 'checkoff.reverse.approve'),
                    "OptionalPermissionKeys" = array_remove(array_remove("OptionalPermissionKeys", 'checkoff.reverse'), 'checkoff.reverse.approve'),
                    "Version" = "Version" + 1
                WHERE ("PermissionKeys" || "OptionalPermissionKeys") && ARRAY['checkoff.reverse', 'checkoff.reverse.approve']::text[];
                """);
        }
    }
}
