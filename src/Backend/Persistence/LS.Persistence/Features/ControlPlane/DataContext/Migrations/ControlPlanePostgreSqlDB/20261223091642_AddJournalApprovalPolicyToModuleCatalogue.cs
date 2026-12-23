using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Features.ControlPlane.DataContext.Migrations.ControlPlanePostgreSqlDB
{
    /// <inheritdoc />
    public partial class AddJournalApprovalPolicyToModuleCatalogue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Operators can change these rows, so each update keeps what they chose. The template gains nothing where it no
            // longer approves journals, or where it would then both prepare journals and decide who approves them.
            migrationBuilder.Sql("""
                UPDATE "ModuleCatalogue"
                SET "PermissionKeys" = '{}'
                WHERE "Id" = '01a26899-de32-7500-88fe-9cfa74abad79' AND "PermissionKeys" = ARRAY['transactions.approve']::text[];

                UPDATE "ModuleCatalogue"
                SET "PermissionKeys" = "PermissionKeys" || ARRAY(
                        SELECT added FROM unnest(ARRAY['transactions.approve.senior', 'journal-approval-policy.manage']::text[]) AS added
                        WHERE NOT added = ANY ("PermissionKeys" || "OptionalPermissionKeys")),
                    "Version" = "Version" + 1
                WHERE "Id" = '01a27c39-ee19-7e53-b958-e9e20829a57c'
                  AND 'transactions.approve' = ANY ("PermissionKeys")
                  AND NOT ("PermissionKeys" || "OptionalPermissionKeys") @> ARRAY['transactions.approve.senior', 'journal-approval-policy.manage']::text[]
                  AND NOT ("PermissionKeys" || "OptionalPermissionKeys") && ARRAY['transactions.create', 'transactions.reverse']::text[];
                """);

            migrationBuilder.InsertData(
                table: "ModuleCatalogue",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "Description", "DisplayOrder", "FeatureFlag", "Icon", "IsActive", "Key", "Kind", "ModuleKey", "OptionalPermissionKeys", "ParentKey", "Path", "PermissionKeys", "Placement", "RoleNames", "RowVersion", "ShowInNavigation", "Title", "UpdatedAt", "UpdatedBy", "Version" },
                values: new object[,]
                {
                    { new Guid("01a2a22f-776b-78aa-96a0-bd4b663c0af8"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "", 0, null, "Menu", true, "journal-approval-policy.manage", 1, "accounting", new string[0], null, "", new string[0], "Sidebar", new string[0], new byte[0], false, "Set journal approval limits and personal ceilings.", null, null, 1 },
                    { new Guid("01a2a22f-776b-7dc6-a923-81df18bb01ec"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "", 0, null, "Menu", true, "transactions.approve.senior", 1, "accounting", new string[0], null, "", new string[0], "Sidebar", new string[0], new byte[0], false, "Approve journals of any amount as a senior approver.", null, null, 1 },
                    { new Guid("01a2a22f-7771-705e-a701-b952d51071f7"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", "Set who must approve journals of each amount.", 28, null, "Rule", true, "accounting-approval-policy", 0, "accounting", new string[0], "accounting", "/accounting/approval-policy", new[] { "journal-approval-policy.manage" }, "Accounting", new string[0], new byte[0], true, "Approval Policy", null, null, 1 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2a22f-776b-78aa-96a0-bd4b663c0af8"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2a22f-776b-7dc6-a923-81df18bb01ec"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2a22f-7771-705e-a701-b952d51071f7"));

            migrationBuilder.Sql("""
                UPDATE "ModuleCatalogue"
                SET "PermissionKeys" = ARRAY['transactions.approve']::text[]
                WHERE "Id" = '01a26899-de32-7500-88fe-9cfa74abad79' AND "PermissionKeys" = '{}';

                UPDATE "ModuleCatalogue"
                SET "PermissionKeys" = array_remove(array_remove("PermissionKeys", 'transactions.approve.senior'), 'journal-approval-policy.manage'),
                    "Version" = "Version" + 1
                WHERE "Id" = '01a27c39-ee19-7e53-b958-e9e20829a57c'
                  AND "PermissionKeys" && ARRAY['transactions.approve.senior', 'journal-approval-policy.manage']::text[];
                """);
        }
    }
}
