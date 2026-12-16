using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Features.ControlPlane.DataContext.Migrations.ControlPlanePostgreSqlDB
{
    /// <inheritdoc />
    public partial class SeedSaccoRoleTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string[]>(
                name: "OptionalPermissionKeys",
                table: "ModuleCatalogue",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.InsertData(
                table: "ModuleCatalogue",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DisplayOrder", "FeatureFlag", "Icon", "IsActive", "Key", "Kind", "ModuleKey", "OptionalPermissionKeys", "ParentKey", "Path", "PermissionKeys", "Placement", "RoleNames", "ShowInNavigation", "Title", "UpdatedAt", "UpdatedBy", "Version" },
                values: new object[,]
                {
                    { new Guid("01a27c39-ee18-76c1-88f1-7c3a49e84911"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "employee", 2, "core", new string[0], null, "", new string[0], "Sidebar", new string[0], false, "Employee (General)", null, null, 1 },
                    { new Guid("01a27c39-ee19-7271-875d-5cd2007b0259"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "hr-officer", 2, "hr", new string[0], null, "", new[] { "departments.view", "departments.create", "departments.edit", "departments.delete", "employees.view", "employees.create", "employees.edit", "employees.delete" }, "Sidebar", new string[0], false, "HR Officer", null, null, 1 },
                    { new Guid("01a27c39-ee19-735c-87a0-5a78ce4b0d28"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "loan-disbursement-officer", 2, "loans", new string[0], null, "", new[] { "applications.view", "applications.disburse", "banking-accounts.view" }, "Sidebar", new string[0], false, "Loan Disbursement Officer", null, null, 1 },
                    { new Guid("01a27c39-ee19-74e4-aae1-7cbf17b01e3d"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "operations-manager", 2, "banking", new[] { "products.view", "products.manage" }, null, "", new[] { "members.view", "banking-products.view", "banking-products.manage", "banking-accounts.view", "teller-tills.manage" }, "Sidebar", new string[0], false, "Operations Manager", null, null, 1 },
                    { new Guid("01a27c39-ee19-74ed-9931-8062e8771de1"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "compliance-officer", 2, "membership", new[] { "banking-accounts.view", "applications.view", "transactions.view" }, null, "", new[] { "members.view" }, "Sidebar", new string[0], false, "Compliance Officer", null, null, 1 },
                    { new Guid("01a27c39-ee19-7519-b991-33b48f519aaf"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "branch-manager", 2, "banking", new[] { "applications.view", "collections.view" }, null, "", new[] { "members.view", "members.approve", "banking-accounts.view", "banking-products.view", "teller-tills.manage", "vault-transfers.create", "transactions.view", "branches.view" }, "Sidebar", new string[0], false, "Branch Manager", null, null, 1 },
                    { new Guid("01a27c39-ee19-75e2-b3dd-f84b8bbb2f77"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "credit-officer", 2, "loans", new string[0], null, "", new[] { "members.view", "products.view", "applications.view", "applications.create", "collections.view", "banking-accounts.view" }, "Sidebar", new string[0], false, "Credit Officer", null, null, 1 },
                    { new Guid("01a27c39-ee19-76b6-81b9-28012b223ffa"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "teller", 2, "banking", new[] { "repayments.create" }, null, "", new[] { "members.view", "banking-accounts.view", "banking-transactions.post" }, "Sidebar", new string[0], false, "Teller", null, null, 1 },
                    { new Guid("01a27c39-ee19-77bb-a55c-0e1016aec8f6"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "board-member", 2, "banking", new[] { "applications.view" }, null, "", new[] { "dividends.view", "dividends.approve", "transactions.view" }, "Sidebar", new string[0], false, "Board Member", null, null, 1 },
                    { new Guid("01a27c39-ee19-7937-a549-a739d7f66987"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "collections-officer", 2, "loans", new string[0], null, "", new[] { "members.view", "applications.view", "collections.view", "collections.manage", "repayments.create" }, "Sidebar", new string[0], false, "Collections Officer", null, null, 1 },
                    { new Guid("01a27c39-ee19-79ab-8b02-d278626da34a"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "payroll-approver", 2, "hr", new string[0], null, "", new[] { "employees.view", "hr.payroll.view", "hr.payroll.close", "hr.payroll.settings" }, "Sidebar", new string[0], false, "Payroll Approver", null, null, 1 },
                    { new Guid("01a27c39-ee19-7c31-be8f-0ee3847ad365"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "credit-committee", 2, "loans", new string[0], null, "", new[] { "members.view", "products.view", "applications.view", "applications.approve" }, "Sidebar", new string[0], false, "Credit Committee Member", null, null, 1 },
                    { new Guid("01a27c39-ee19-7c99-81ba-c7aed5503da0"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "accountant", 2, "accounting", new[] { "checkoff.view", "checkoff.prepare", "opening-balances.view", "opening-balances.prepare", "dividends.view", "dividends.manage" }, null, "", new[] { "transactions.view", "transactions.create", "gl-mappings.view", "gl-mappings.manage", "accounting-integrations.view", "accounting-integrations.retry" }, "Sidebar", new string[0], false, "Accountant", null, null, 1 },
                    { new Guid("01a27c39-ee19-7c9d-87b8-b9b886d48670"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "payroll-officer", 2, "hr", new string[0], null, "", new[] { "employees.view", "hr.payroll.view", "hr.payroll.run" }, "Sidebar", new string[0], false, "Payroll Officer", null, null, 1 },
                    { new Guid("01a27c39-ee19-7d56-a10d-3c6c550b3902"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "fosa-officer", 2, "banking", new string[0], null, "", new[] { "members.view", "banking-products.view", "banking-accounts.view", "banking-accounts.open", "banking-transactions.post" }, "Sidebar", new string[0], false, "FOSA Officer", null, null, 1 },
                    { new Guid("01a27c39-ee19-7e53-b958-e9e20829a57c"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "finance-manager", 2, "accounting", new[] { "opening-balances.view", "opening-balances.approve", "checkoff.view", "checkoff.post", "dividends.view", "hr.payroll.view" }, null, "", new[] { "transactions.view", "transactions.approve", "financial-years.close", "gl-mappings.view", "accounting-integrations.view", "branches.view" }, "Sidebar", new string[0], false, "Finance Manager", null, null, 1 },
                    { new Guid("01a27c39-ee19-7f49-8ce2-e63681eb58d1"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "treasurer", 2, "banking", new[] { "applications.view", "collections.view", "checkoff.view" }, null, "", new[] { "transactions.view", "dividends.view", "banking-accounts.view" }, "Sidebar", new string[0], false, "Treasurer", null, null, 1 },
                    { new Guid("01a27c39-ee19-7f4e-996e-346b76ce22b4"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "auditor", 2, "accounting", new[] { "members.view", "banking-products.view", "banking-accounts.view", "dividends.view", "products.view", "applications.view", "collections.view", "checkoff.view", "opening-balances.view", "employees.view", "hr.payroll.view" }, null, "", new[] { "transactions.view", "gl-mappings.view", "accounting-integrations.view", "branches.view" }, "Sidebar", new string[0], false, "Internal Auditor", null, null, 1 },
                    { new Guid("01a27c39-ee19-7f53-9f75-cc59df62c239"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "membership-officer", 2, "membership", new string[0], null, "", new[] { "members.view", "members.create", "members.edit" }, "Sidebar", new string[0], false, "Membership Officer", null, null, 1 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee18-76c1-88f1-7c3a49e84911"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7271-875d-5cd2007b0259"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-735c-87a0-5a78ce4b0d28"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-74e4-aae1-7cbf17b01e3d"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-74ed-9931-8062e8771de1"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7519-b991-33b48f519aaf"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-75e2-b3dd-f84b8bbb2f77"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-76b6-81b9-28012b223ffa"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-77bb-a55c-0e1016aec8f6"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7937-a549-a739d7f66987"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-79ab-8b02-d278626da34a"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7c31-be8f-0ee3847ad365"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7c99-81ba-c7aed5503da0"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7c9d-87b8-b9b886d48670"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7d56-a10d-3c6c550b3902"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7e53-b958-e9e20829a57c"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7f49-8ce2-e63681eb58d1"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7f4e-996e-346b76ce22b4"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27c39-ee19-7f53-9f75-cc59df62c239"));

            migrationBuilder.DropColumn(
                name: "OptionalPermissionKeys",
                table: "ModuleCatalogue");
        }
    }
}
