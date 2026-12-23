using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Features.ControlPlane.DataContext.Migrations.ControlPlanePostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddJournalReversalToModuleCatalogue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Operators can change these rows, so each update keeps what they chose. The template gains nothing where it would
            // then both prepare and approve reversals.
            migrationBuilder.Sql("""
                UPDATE "ModuleCatalogue"
                SET "PermissionKeys" = '{}'
                WHERE "Id" = '01a26899-de31-742e-b9f4-60fe10421f16' AND "PermissionKeys" = ARRAY['transactions.create']::text[];

                UPDATE "ModuleCatalogue"
                SET "PermissionKeys" = array_append("PermissionKeys", 'transactions.reverse'), "Version" = "Version" + 1
                WHERE "Id" = '01a27c39-ee19-7c99-81ba-c7aed5503da0'
                  AND NOT 'transactions.reverse' = ANY ("PermissionKeys")
                  AND NOT ("PermissionKeys" || "OptionalPermissionKeys") && ARRAY['transactions.approve', 'transactions.approve.senior']::text[];
                """);

            migrationBuilder.InsertData(
                table: "ModuleCatalogue",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "Description", "DisplayOrder", "FeatureFlag", "Icon", "IsActive", "Key", "Kind", "ModuleKey", "OptionalPermissionKeys", "ParentKey", "Path", "PermissionKeys", "Placement", "RoleNames", "RowVersion", "ShowInNavigation", "Title", "UpdatedAt", "UpdatedBy", "Version" },
                values: new object[,]
                {
                    { new Guid("01a29f73-b0a5-782b-a0b0-50ec52351667"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "", 0, null, "Menu", true, "transactions.reverse", 1, "accounting", new string[0], null, "", new string[0], "Sidebar", new string[0], new byte[0], false, "Reverse posted journals entered by staff.", null, null, 1 },
                    { new Guid("01a29f73-b0a6-78e3-985d-bdbfd0506101"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "Look up posted journals and reverse the ones staff entered.", 26, null, "MenuBook", true, "accounting-journals", 0, "accounting", new string[0], "accounting", "/accounting/journals", new[] { "transactions.view" }, "Accounting", new string[0], new byte[0], true, "Journals Register", null, null, 1 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a29f73-b0a5-782b-a0b0-50ec52351667"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a29f73-b0a6-78e3-985d-bdbfd0506101"));

            migrationBuilder.Sql("""
                UPDATE "ModuleCatalogue"
                SET "PermissionKeys" = ARRAY['transactions.create']::text[]
                WHERE "Id" = '01a26899-de31-742e-b9f4-60fe10421f16' AND "PermissionKeys" = '{}';

                UPDATE "ModuleCatalogue"
                SET "PermissionKeys" = array_remove("PermissionKeys", 'transactions.reverse'), "Version" = "Version" + 1
                WHERE "Id" = '01a27c39-ee19-7c99-81ba-c7aed5503da0' AND 'transactions.reverse' = ANY ("PermissionKeys");
                """);
        }
    }
}
