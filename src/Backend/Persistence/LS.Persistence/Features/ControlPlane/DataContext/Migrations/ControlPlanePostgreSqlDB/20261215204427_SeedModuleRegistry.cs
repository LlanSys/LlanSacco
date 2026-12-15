using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LS.Persistence.Features.ControlPlane.DataContext.Migrations.ControlPlanePostgreSqlDB
{
    /// <inheritdoc />
    public partial class SeedModuleRegistry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "ModuleCatalogue",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DisplayOrder", "FeatureFlag", "Icon", "IsActive", "Key", "Kind", "ModuleKey", "ParentKey", "Path", "PermissionKeys", "Placement", "RoleNames", "ShowInNavigation", "Title", "UpdatedAt", "UpdatedBy", "Version" },
                values: new object[,]
                {
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10101"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "users.view", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "View application users.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10102"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "users.create", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "Create application users.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10103"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "users.edit", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "Update application users.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10104"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "users.deactivate", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "Deactivate application users.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10105"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "users.manage_roles", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "Manage user role assignments.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10106"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "users.manage_permissions", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "Manage direct user permissions.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10201"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "roles.view", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "View platform roles.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10202"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "roles.create", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "Create platform roles.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10203"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "roles.edit", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "Update platform roles.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10204"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "roles.delete", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "Delete platform roles.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10205"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "roles.manage_permissions", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "Manage role permission assignments.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10301"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "departments.view", 1, "hr", null, "", new string[0], "Sidebar", new string[0], false, "View departments.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10302"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "departments.create", 1, "hr", null, "", new string[0], "Sidebar", new string[0], false, "Create departments.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10303"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "departments.edit", 1, "hr", null, "", new string[0], "Sidebar", new string[0], false, "Update departments.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10304"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "departments.delete", 1, "hr", null, "", new string[0], "Sidebar", new string[0], false, "Delete departments.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10401"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "employees.view", 1, "hr", null, "", new string[0], "Sidebar", new string[0], false, "View employees.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10402"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "employees.create", 1, "hr", null, "", new string[0], "Sidebar", new string[0], false, "Create employees.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10403"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "employees.edit", 1, "hr", null, "", new string[0], "Sidebar", new string[0], false, "Update employees.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10404"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "employees.delete", 1, "hr", null, "", new string[0], "Sidebar", new string[0], false, "Delete employees.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10405"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "payroll.view", 1, "hr", null, "", new string[0], "Sidebar", new string[0], false, "View payroll runs.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10406"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "payroll.manage", 1, "hr", null, "", new string[0], "Sidebar", new string[0], false, "Run and close payroll periods.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10601"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "menus.view", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "View menu catalog.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10602"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "menus.create", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "Create menu items.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10603"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "menus.edit", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "Update menu items.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10604"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "menus.delete", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "Delete menu items.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10701"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "payments.view", 1, "payments", null, "", new string[0], "Sidebar", new string[0], false, "View payment history and provider readiness.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10702"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "payments.create", 1, "payments", null, "", new string[0], "Sidebar", new string[0], false, "Initiate payment checkout flows.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10703"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "payments.admin", 1, "payments", null, "", new string[0], "Sidebar", new string[0], false, "Manage M-Pesa payment administration actions.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10901"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "members.view", 1, "membership", null, "", new string[0], "Sidebar", new string[0], false, "View members.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10902"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "members.create", 1, "membership", null, "", new string[0], "Sidebar", new string[0], false, "Create members.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10903"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "members.edit", 1, "membership", null, "", new string[0], "Sidebar", new string[0], false, "Update members.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10904"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "members.approve", 1, "membership", null, "", new string[0], "Sidebar", new string[0], false, "Approve member onboarding requests.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "products.view", 1, "loans", null, "", new string[0], "Sidebar", new string[0], false, "View loan products.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "products.manage", 1, "loans", null, "", new string[0], "Sidebar", new string[0], false, "Manage loan products.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "applications.view", 1, "loans", null, "", new string[0], "Sidebar", new string[0], false, "View loan applications.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11004"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "applications.create", 1, "loans", null, "", new string[0], "Sidebar", new string[0], false, "Apply for loans.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11005"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "applications.approve", 1, "loans", null, "", new string[0], "Sidebar", new string[0], false, "Approve loan applications.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11006"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "repayments.create", 1, "loans", null, "", new string[0], "Sidebar", new string[0], false, "Process loan repayments.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11101"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "transactions.view", 1, "accounting", null, "", new string[0], "Sidebar", new string[0], false, "View accounting transactions.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11102"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "transactions.create", 1, "accounting", null, "", new string[0], "Sidebar", new string[0], false, "Post transactions.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11103"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "transactions.approve", 1, "accounting", null, "", new string[0], "Sidebar", new string[0], false, "Approve pending transactions.", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10101"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 1, null, "Dashboard", true, "dashboard", 0, "core", null, "/dashboard", new string[0], "Sidebar", new string[0], true, "Dashboard", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10201"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 100, null, "AdminPanelSettings", true, "admin", 0, "core", null, "/admin", new string[0], "Sidebar", new string[0], true, "Admin", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10402"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 80, null, "CreditCard", true, "admin-payments", 0, "payments", "admin", "/features/payments", new[] { "payments.view" }, "AdminCenter", new string[0], true, "Payments", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10601"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 10, null, "AccountBalance", true, "accounting", 0, "accounting", null, "/accounting", new string[0], "Sidebar", new string[0], true, "Accounting", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10701"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 40, null, "People", true, "membership", 0, "membership", null, "/membership", new string[0], "Sidebar", new string[0], true, "Membership", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10801"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 30, null, "Money", true, "loans", 0, "loans", null, "/loans", new string[0], "Sidebar", new string[0], true, "Loans", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10901"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 20, null, "Badge", true, "hr", 0, "hr", null, "/hr", new string[0], "Sidebar", new string[0], true, "HR & Payroll", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c11001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 35, null, "Savings", true, "banking", 0, "banking", null, "/banking", new[] { "banking-products.view" }, "Sidebar", new string[0], true, "Banking", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c11002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 10, null, "Savings", true, "banking-savings-products", 0, "banking", "banking", "/banking/savings-products", new[] { "banking-products.view" }, "Banking", new string[0], true, "Savings Products", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c11003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 20, null, "PieChart", true, "banking-share-products", 0, "banking", "banking", "/banking/share-products", new[] { "banking-products.view" }, "Banking", new string[0], true, "Share Products", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20102"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 20, null, "AccountTree", true, "admin-departments", 0, "hr", "admin", "/admin/departments", new string[0], "AdminCenter", new string[0], true, "Departments", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20103"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 30, null, "Badge", true, "admin-employees", 0, "hr", "admin", "/admin/employees", new string[0], "AdminCenter", new string[0], true, "Employees", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20104"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 40, null, "MenuOpen", true, "admin-menus", 0, "iam", "admin", "/admin/menus", new string[0], "AdminCenter", new string[0], true, "Menus", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20107"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 50, null, "Settings", true, "admin-org-settings", 0, "core", "admin", "/admin/org-settings", new string[0], "AdminCenter", new string[0], true, "Org Settings", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20110"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 70, null, "LockPerson", true, "admin-access-catalog", 0, "iam", "admin", "/admin/access-catalog", new string[0], "AdminCenter", new string[0], true, "Access Catalog", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20111"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 60, null, "Group", true, "admin-iam", 0, "iam", "admin", "/admin/iam", new string[0], "AdminCenter", new string[0], true, "Identity & Access", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40101"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 30, null, "Receipt", true, "accounting-trial-balance", 0, "accounting", "accounting", "/accounting/trial-balance", new string[0], "Accounting", new string[0], true, "Trial Balance", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40102"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 40, null, "TrendingUp", true, "accounting-income-statement", 0, "accounting", "accounting", "/accounting/income-statement", new string[0], "Accounting", new string[0], true, "Income Statement", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40103"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 50, null, "AccountBalanceWallet", true, "accounting-balance-sheet", 0, "accounting", "accounting", "/accounting/balance-sheet", new string[0], "Accounting", new string[0], true, "Balance Sheet", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40104"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 10, null, "AccountTree", true, "accounting-chart-of-accounts", 0, "accounting", "accounting", "/accounting/chart-of-accounts", new string[0], "Accounting", new string[0], true, "Chart of Accounts", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40105"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 20, null, "EditNote", true, "accounting-journal-entry", 0, "accounting", "accounting", "/accounting/journal-entry", new string[0], "Accounting", new string[0], true, "Journal Entry", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40106"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 60, null, "SyncProblem", true, "accounting-dlq", 0, "accounting", "accounting", "/accounting/dlq", new string[0], "Accounting", new string[0], true, "Integration DLQ", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c50101"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 10, null, "PersonAdd", true, "membership-onboarding", 0, "membership", "membership", "/membership/onboarding", new string[0], "Membership", new string[0], true, "Member Onboarding", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c50102"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 20, null, "HowToReg", true, "membership-pending-approvals", 0, "membership", "membership", "/membership/pending-approvals", new string[0], "Membership", new string[0], true, "Pending Approvals", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c60101"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 10, null, "Category", true, "loans-products", 0, "loans", "loans", "/loans/products", new[] { "products.view" }, "Loans", new string[0], true, "Loan Products", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c60102"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 20, null, "Assignment", true, "loans-applications", 0, "loans", "loans", "/loans/applications", new[] { "applications.view" }, "Loans", new string[0], true, "Loan Applications", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c70101"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 10, null, "Payments", true, "hr-payroll", 0, "hr", "hr", "/hr/payroll", new[] { "hr.payroll.view" }, "Hr", new string[0], true, "Payroll", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c70102"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 20, null, "Settings", true, "hr-payroll-settings", 0, "hr", "hr", "/hr/payroll/settings", new[] { "hr.payroll.settings" }, "Hr", new string[0], true, "Payroll Settings", null, null, 1 },
                    { new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c70103"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 30, null, "FactCheck", true, "hr-checkoff", 0, "checkoff", "hr", "/checkoff/batches", new[] { "checkoff.view" }, "Hr", new string[0], true, "Checkoff", null, null, 1 },
                    { new Guid("01a20921-9d5f-7902-9430-1ce4ec5562c9"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "accounting-integrations.view", 1, "accounting", null, "", new string[0], "Sidebar", new string[0], false, "View integration failure summaries.", null, null, 1 },
                    { new Guid("01a20921-9d63-7191-a608-ae2202a6708a"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "banking-accounts.view", 1, "banking", null, "", new string[0], "Sidebar", new string[0], false, "View member banking accounts.", null, null, 1 },
                    { new Guid("01a20921-9d63-71ea-bb31-1a70f75367d8"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "banking-transactions.post", 1, "banking", null, "", new string[0], "Sidebar", new string[0], false, "Post banking transactions.", null, null, 1 },
                    { new Guid("01a20921-9d63-74bd-aa17-eeb1ba2ffbbc"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "banking-products.view", 1, "banking", null, "", new string[0], "Sidebar", new string[0], false, "View banking products.", null, null, 1 },
                    { new Guid("01a20921-9d63-7580-9ac2-4f9a9298c180"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "banking-accounts.open", 1, "banking", null, "", new string[0], "Sidebar", new string[0], false, "Open member banking accounts.", null, null, 1 },
                    { new Guid("01a20921-9d63-78ec-90da-6e691c73eac8"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "teller-tills.manage", 1, "banking", null, "", new string[0], "Sidebar", new string[0], false, "Open and close teller tills.", null, null, 1 },
                    { new Guid("01a20921-9d63-7c8d-91b5-e505e23f0d68"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "accounting-integrations.retry", 1, "accounting", null, "", new string[0], "Sidebar", new string[0], false, "Replay failed accounting events.", null, null, 1 },
                    { new Guid("01a20921-9d63-7d8e-939f-6c2960120723"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "vault-transfers.create", 1, "banking", null, "", new string[0], "Sidebar", new string[0], false, "Transfer cash from a teller till to the vault.", null, null, 1 },
                    { new Guid("01a20921-9d63-7d98-a492-2aee5ad38552"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "banking-products.manage", 1, "banking", null, "", new string[0], "Sidebar", new string[0], false, "Maintain deposit, savings and share products.", null, null, 1 },
                    { new Guid("01a20921-9d64-7157-9414-0262f9f8d530"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "checkoff.view", 1, "checkoff", null, "", new string[0], "Sidebar", new string[0], false, "View check-off batches and employers.", null, null, 1 },
                    { new Guid("01a20921-9d64-7399-8bc5-b0fb72d44f60"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "collections.manage", 1, "loans", null, "", new string[0], "Sidebar", new string[0], false, "Maintain collection cases, actions and promises.", null, null, 1 },
                    { new Guid("01a20921-9d64-7425-a488-6ed6904e1fdb"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "collections.view", 1, "loans", null, "", new string[0], "Sidebar", new string[0], false, "View collection cases and promises.", null, null, 1 },
                    { new Guid("01a20921-9d64-778c-b95e-c79716ba6413"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "applications.disburse", 1, "loans", null, "", new string[0], "Sidebar", new string[0], false, "Disburse approved loan applications.", null, null, 1 },
                    { new Guid("01a20921-9d64-79bf-bdb1-7f4b0dd7ff85"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "checkoff.post", 1, "checkoff", null, "", new string[0], "Sidebar", new string[0], false, "Post validated check-off deductions.", null, null, 1 },
                    { new Guid("01a20921-9d64-7b09-913d-2e2aeb429c9f"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "checkoff.prepare", 1, "checkoff", null, "", new string[0], "Sidebar", new string[0], false, "Prepare and validate check-off batches.", null, null, 1 },
                    { new Guid("01a20929-f9a7-7156-a0dd-0d98c3d5a34a"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "hr.payroll.view", 1, "hr", null, "", new string[0], "Sidebar", new string[0], false, "View payroll periods, summaries, and payslips.", null, null, 1 },
                    { new Guid("01a20929-f9ab-781c-8205-f7e45e20ff03"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "hr.payroll.run", 1, "hr", null, "", new string[0], "Sidebar", new string[0], false, "Run payroll for a period.", null, null, 1 },
                    { new Guid("01a20929-f9ab-7a9e-a2ab-2dc3066cc88b"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "hr.payroll.settings", 1, "hr", null, "", new string[0], "Sidebar", new string[0], false, "Read and maintain payroll configuration.", null, null, 1 },
                    { new Guid("01a20929-f9ab-7b37-8add-a1468ed88e5e"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "hr.payroll.close", 1, "hr", null, "", new string[0], "Sidebar", new string[0], false, "Close a processed payroll period.", null, null, 1 },
                    { new Guid("01a20ff5-7ec4-7113-a3ae-3c9c907935a7"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "dividends.manage", 1, "banking", null, "", new string[0], "Sidebar", new string[0], false, "Declare dividends and run calculations.", null, null, 1 },
                    { new Guid("01a20ff5-7ec4-77ac-bce3-a53b71c84f75"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "dividends.approve", 1, "banking", null, "", new string[0], "Sidebar", new string[0], false, "Approve declarations and post distributions.", null, null, 1 },
                    { new Guid("01a20ff5-7ec4-7cdb-8cc8-0cd7f7ecb4f3"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "dividends.view", 1, "banking", null, "", new string[0], "Sidebar", new string[0], false, "View dividend declarations.", null, null, 1 },
                    { new Guid("01a229fb-a490-764e-88df-3a67106828d4"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "opening-balances.approve", 1, "cutover", null, "", new string[0], "Sidebar", new string[0], false, "Approve or reject a validated opening-balance batch (not its preparer).", null, null, 1 },
                    { new Guid("01a229fb-a490-7add-aea4-aac5ca5ef4bc"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "opening-balances.prepare", 1, "cutover", null, "", new string[0], "Sidebar", new string[0], false, "Upload opening-balance batches and run the dry run.", null, null, 1 },
                    { new Guid("01a229fb-a490-7f30-8d75-2ab537a3c2b1"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "opening-balances.view", 1, "cutover", null, "", new string[0], "Sidebar", new string[0], false, "View opening-balance batches, exceptions and control reports.", null, null, 1 },
                    { new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a01"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "sign_in.view", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "View the Microsoft directories and Google domains bound for sign-in.", null, null, 1 },
                    { new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a02"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "sign_in.manage", 1, "iam", null, "", new string[0], "Sidebar", new string[0], false, "Connect and remove Microsoft directories and Google domains for sign-in.", null, null, 1 },
                    { new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0b01"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 65, null, "LockPerson", true, "admin-sign-in", 0, "iam", "admin", "/admin/sign-in", new[] { "sign_in.view" }, "AdminCenter", new string[0], true, "Sign-In Directories", null, null, 1 },
                    { new Guid("01a254b2-e040-7376-93b3-8fdd2176fdf6"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "financial-years.close", 1, "accounting", null, "", new string[0], "Sidebar", new string[0], false, "Lock and reopen financial years.", null, null, 1 },
                    { new Guid("01a254b2-e043-7863-a2ce-3f5b7d738f32"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 70, null, "FactCheck", true, "accounting-balance-check", 0, "accounting", "accounting", "/accounting/balance-check", new[] { "transactions.view" }, "Accounting", new string[0], true, "Balance Check", null, null, 1 },
                    { new Guid("01a254b2-e043-7d62-8d77-bbaa6cf66998"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 80, null, "Lock", true, "accounting-financial-years", 0, "accounting", "accounting", "/accounting/financial-years", new[] { "transactions.view" }, "Accounting", new string[0], true, "Financial Years", null, null, 1 },
                    { new Guid("01a26899-de31-742e-b9f4-60fe10421f16"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 22, null, "Outbox", true, "accounting-my-journals", 0, "accounting", "accounting", "/accounting/journals/mine", new[] { "transactions.create" }, "Accounting", new string[0], true, "My Submitted Journals", null, null, 1 },
                    { new Guid("01a26899-de32-7500-88fe-9cfa74abad79"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 24, null, "Approval", true, "accounting-journal-approvals", 0, "accounting", "accounting", "/accounting/journals/pending", new[] { "transactions.approve" }, "Accounting", new string[0], true, "Journal Approvals", null, null, 1 },
                    { new Guid("01a26f65-3e3a-7018-826e-16f07f739249"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "branches.view", 1, "core", null, "", new string[0], "Sidebar", new string[0], false, "View branches and staff branch assignments.", null, null, 1 },
                    { new Guid("01a26f65-3e3d-7810-8baf-dcca0effcb9b"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "branches.manage", 1, "core", null, "", new string[0], "Sidebar", new string[0], false, "Maintain branches and assign staff to them.", null, null, 1 },
                    { new Guid("01a26f65-3e3f-7c05-91f6-46a0e3a3e975"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 15, null, "Store", true, "admin-branches", 0, "core", "admin", "/admin/branches", new[] { "branches.view" }, "AdminCenter", new string[0], true, "Branches", null, null, 1 },
                    { new Guid("01a27b72-0e2f-7af9-a13b-0fee85f3cadb"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "iam-administrator", 2, "iam", null, "", new[] { "users.view", "users.create", "users.edit", "users.deactivate", "users.manage_roles", "users.manage_permissions", "sign_in.view", "sign_in.manage", "roles.view", "roles.create", "roles.edit", "roles.delete", "roles.manage_permissions", "menus.view", "menus.create", "menus.edit", "menus.delete" }, "Sidebar", new string[0], false, "Tenant Administrator", null, null, 1 },
                    { new Guid("01a2bd10-4c1e-7a31-9f52-6d0b3e8a1c01"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "gl-mappings.view", 1, "accounting", null, "", new string[0], "Sidebar", new string[0], false, "View transaction-type GL mappings.", null, null, 1 },
                    { new Guid("01a2bd10-4c1e-7a31-9f52-6d0b3e8a1c02"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", 0, null, "Menu", true, "gl-mappings.manage", 1, "accounting", null, "", new string[0], "Sidebar", new string[0], false, "Configure transaction-type GL mappings.", null, null, 1 }
                });

            migrationBuilder.InsertData(
                table: "ModuleDefinitions",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "DependencyKeys", "Description", "IsActive", "IsRetired", "Key", "Name", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("01a27b72-0e2d-762e-ad8b-e121c60693b3"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", new string[0], "Dashboard, organisation settings and branches.", true, false, "core", "Core workspace", null, null },
                    { new Guid("01a27b72-0e2e-7121-9b7f-e086ed74ca14"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", new[] { "core" }, "Member onboarding, approval and records.", true, false, "membership", "Membership", null, null },
                    { new Guid("01a27b72-0e2e-7185-9a30-00b71cc378dc"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", new[] { "core" }, "Departments, employees and payroll.", true, false, "hr", "HR and payroll", null, null },
                    { new Guid("01a27b72-0e2e-720c-99f3-4de724d9d728"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", new[] { "core" }, "Chart of accounts, journals, financial years and reports.", true, false, "accounting", "Accounting", null, null },
                    { new Guid("01a27b72-0e2e-7303-baec-e9ce6d614951"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", new[] { "core" }, "Users, roles, permissions, sign-in and navigation.", true, false, "iam", "Identity and access", null, null },
                    { new Guid("01a27b72-0e2e-7889-9e73-b3b80992c511"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", new[] { "core", "accounting", "banking", "loans", "membership" }, "Opening balances brought in from the previous system.", true, false, "cutover", "Data take-on", null, null },
                    { new Guid("01a27b72-0e2e-78b5-9a87-be6d0a00259c"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", new[] { "core" }, "Payment history, checkout and provider administration.", true, false, "payments", "Payments", null, null },
                    { new Guid("01a27b72-0e2e-78f7-8537-4602a504f3f6"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", new[] { "core", "banking", "loans", "membership" }, "Employer checkoff batches posted to savings, shares and loans.", true, false, "checkoff", "Checkoff", null, null },
                    { new Guid("01a27b72-0e2e-78f8-b8e8-04ea60ea38cd"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", new[] { "core", "accounting", "membership" }, "Savings, shares, deposits, tellers and dividends.", true, false, "banking", "Banking", null, null },
                    { new Guid("01a27b72-0e2e-7930-ac37-786b657effff"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", new[] { "core" }, "Sample pages that show what the platform can do.", true, false, "showcase", "Feature showcase", null, null },
                    { new Guid("01a27b72-0e2e-7ed6-aa6e-ce7a2dabdff7"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "System", new[] { "core", "accounting", "banking", "membership" }, "Loan products, applications, guarantors, repayments and collections.", true, false, "loans", "Loans", null, null }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10101"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10102"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10103"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10104"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10105"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10106"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10201"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10202"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10203"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10204"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10205"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10301"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10302"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10303"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10304"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10401"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10402"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10403"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10404"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10405"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10406"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10601"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10602"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10603"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10604"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10701"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10702"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10703"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10901"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10902"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10903"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b10904"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11001"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11002"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11003"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11004"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11005"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11006"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11101"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11102"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9b11103"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10101"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10201"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10402"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10601"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10701"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10801"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c10901"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c11001"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c11002"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c11003"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20102"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20103"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20104"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20107"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20110"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c20111"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40101"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40102"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40103"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40104"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40105"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c40106"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c50101"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c50102"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c60101"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c60102"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c70101"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c70102"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("018fd81d-2c94-7ad0-a4a3-f1edb9c70103"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d5f-7902-9430-1ce4ec5562c9"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d63-7191-a608-ae2202a6708a"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d63-71ea-bb31-1a70f75367d8"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d63-74bd-aa17-eeb1ba2ffbbc"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d63-7580-9ac2-4f9a9298c180"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d63-78ec-90da-6e691c73eac8"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d63-7c8d-91b5-e505e23f0d68"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d63-7d8e-939f-6c2960120723"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d63-7d98-a492-2aee5ad38552"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d64-7157-9414-0262f9f8d530"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d64-7399-8bc5-b0fb72d44f60"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d64-7425-a488-6ed6904e1fdb"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d64-778c-b95e-c79716ba6413"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d64-79bf-bdb1-7f4b0dd7ff85"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20921-9d64-7b09-913d-2e2aeb429c9f"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20929-f9a7-7156-a0dd-0d98c3d5a34a"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20929-f9ab-781c-8205-f7e45e20ff03"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20929-f9ab-7a9e-a2ab-2dc3066cc88b"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20929-f9ab-7b37-8add-a1468ed88e5e"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20ff5-7ec4-7113-a3ae-3c9c907935a7"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20ff5-7ec4-77ac-bce3-a53b71c84f75"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a20ff5-7ec4-7cdb-8cc8-0cd7f7ecb4f3"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a229fb-a490-764e-88df-3a67106828d4"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a229fb-a490-7add-aea4-aac5ca5ef4bc"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a229fb-a490-7f30-8d75-2ab537a3c2b1"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a01"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a02"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a24b10-3c51-7d2e-9a40-6f2b8c1d0b01"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a254b2-e040-7376-93b3-8fdd2176fdf6"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a254b2-e043-7863-a2ce-3f5b7d738f32"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a254b2-e043-7d62-8d77-bbaa6cf66998"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a26899-de31-742e-b9f4-60fe10421f16"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a26899-de32-7500-88fe-9cfa74abad79"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a26f65-3e3a-7018-826e-16f07f739249"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a26f65-3e3d-7810-8baf-dcca0effcb9b"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a26f65-3e3f-7c05-91f6-46a0e3a3e975"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2f-7af9-a13b-0fee85f3cadb"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2bd10-4c1e-7a31-9f52-6d0b3e8a1c01"));

            migrationBuilder.DeleteData(
                table: "ModuleCatalogue",
                keyColumn: "Id",
                keyValue: new Guid("01a2bd10-4c1e-7a31-9f52-6d0b3e8a1c02"));

            migrationBuilder.DeleteData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2d-762e-ad8b-e121c60693b3"));

            migrationBuilder.DeleteData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-7121-9b7f-e086ed74ca14"));

            migrationBuilder.DeleteData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-7185-9a30-00b71cc378dc"));

            migrationBuilder.DeleteData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-720c-99f3-4de724d9d728"));

            migrationBuilder.DeleteData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-7303-baec-e9ce6d614951"));

            migrationBuilder.DeleteData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-7889-9e73-b3b80992c511"));

            migrationBuilder.DeleteData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-78b5-9a87-be6d0a00259c"));

            migrationBuilder.DeleteData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-78f7-8537-4602a504f3f6"));

            migrationBuilder.DeleteData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-78f8-b8e8-04ea60ea38cd"));

            migrationBuilder.DeleteData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-7930-ac37-786b657effff"));

            migrationBuilder.DeleteData(
                table: "ModuleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("01a27b72-0e2e-7ed6-aa6e-ce7a2dabdff7"));
        }
    }
}
