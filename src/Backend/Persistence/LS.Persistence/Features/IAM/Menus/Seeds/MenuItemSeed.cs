using LS.Domain.Features.IAM.Menus.Entities;

namespace LS.Persistence.Features.IAM.Menus.Seeds;

internal static class MenuItemSeed
{
    private static readonly DateTimeOffset SeedCreatedAt = new(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    private static readonly Guid SeedTenantId = new("0194f700-0000-7000-8000-000000000001");

    private static readonly Guid DashboardId = Guid.Parse("018fd81d-2c94-7ad0-a4a3-f1edb9c10101");
    private static readonly Guid AdminId = Guid.Parse("018fd81d-2c94-7ad0-a4a3-f1edb9c10201");
    private static readonly Guid ControlPanelId = Guid.Parse("018fd81d-2c94-7ad0-a4a3-f1edb9c10501");
    private static readonly Guid AccountingId = Guid.Parse("018fd81d-2c94-7ad0-a4a3-f1edb9c10601");
    private static readonly Guid MembershipId = Guid.Parse("018fd81d-2c94-7ad0-a4a3-f1edb9c10701");
    private static readonly Guid LoansId = Guid.Parse("018fd81d-2c94-7ad0-a4a3-f1edb9c10801");
    private static readonly Guid BankingId = Guid.Parse("018fd81d-2c94-7ad0-a4a3-f1edb9c11001");
    private static readonly Guid CheckoffId = Guid.Parse("018fd81d-2c94-7ad0-a4a3-f1edb9c70103");
    private static readonly Guid HrId = Guid.Parse("018fd81d-2c94-7ad0-a4a3-f1edb9c10901");

    internal static IReadOnlyList<MenuItem> Items =>
    [
        Create(DashboardId, null, null, "dashboard", "Dashboard", "Operations dashboard.", "/dashboard", "Dashboard", "Sidebar", null, "core", 1),

        Create(AccountingId, null, null, "accounting", "Accounting", "Financial operations and reports.", "/accounting", "AccountBalance", "Sidebar", null, "accounting", 10),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c40104", AccountingId, null, "accounting-chart-of-accounts", "Chart of Accounts", "Manage Chart of Accounts.", "/accounting/chart-of-accounts", "AccountTree", "Accounting", null, "accounting", 10),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c40105", AccountingId, null, "accounting-journal-entry", "Journal Entry", "Create new journal entries.", "/accounting/journal-entry", "EditNote", "Accounting", null, "accounting", 20),
        Create("01a26899-de31-742e-b9f4-60fe10421f16", AccountingId, null, "accounting-my-journals", "My Submitted Journals", "Follow the journals you submitted for approval.", "/accounting/journals/mine", "Outbox", "Accounting", null, "accounting", 22),
        Create("01a26899-de32-7500-88fe-9cfa74abad79", AccountingId, null, "accounting-journal-approvals", "Journal Approvals", "Approve or reject journals entered by others.", "/accounting/journals/pending", "Approval", "Accounting", null, "accounting", 24),
        Create("01a29f73-b0a6-78e3-985d-bdbfd0506101", AccountingId, null, "accounting-journals", "Journals Register", "Look up posted journals and reverse the ones staff entered.", "/accounting/journals", "MenuBook", "Accounting", "transactions.view", "accounting", 26),
        Create("01a2a22f-7771-705e-a701-b952d51071f7", AccountingId, null, "accounting-approval-policy", "Approval Policy", "Set who must approve journals of each amount.", "/accounting/approval-policy", "Rule", "Accounting", "journal-approval-policy.manage", "accounting", 28),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c40101", AccountingId, null, "accounting-trial-balance", "Trial Balance", "View Trial Balance.", "/accounting/trial-balance", "Receipt", "Accounting", null, "accounting", 30),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c40102", AccountingId, null, "accounting-income-statement", "Income Statement", "View Income Statement.", "/accounting/income-statement", "TrendingUp", "Accounting", null, "accounting", 40),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c40103", AccountingId, null, "accounting-balance-sheet", "Balance Sheet", "View Balance Sheet.", "/accounting/balance-sheet", "AccountBalanceWallet", "Accounting", null, "accounting", 50),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c40106", AccountingId, null, "accounting-dlq", "Integration DLQ", "Integration Errors (DLQ).", "/accounting/dlq", "SyncProblem", "Accounting", null, "accounting", 60),
        Create("01a254b2-e043-7863-a2ce-3f5b7d738f32", AccountingId, null, "accounting-balance-check", "Balance Check", "Compare members' balances with the ledger.", "/accounting/balance-check", "FactCheck", "Accounting", "transactions.view", "accounting", 70),
        Create("01a254b2-e043-7d62-8d77-bbaa6cf66998", AccountingId, null, "accounting-financial-years", "Financial Years", "Lock finished financial years.", "/accounting/financial-years", "Lock", "Accounting", "transactions.view", "accounting", 80),

        Create(HrId, null, null, "hr", "HR & Payroll", "Human resources and payroll processing.", "/hr", "Badge", "Sidebar", null, "hr", 20),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c70101", HrId, null, "hr-payroll", "Payroll", "Run and manage payroll.", "/hr/payroll", "Payments", "Hr", "hr.payroll.view", "hr", 10),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c70102", HrId, null, "hr-payroll-settings", "Payroll Settings", "Configure payroll parameters.", "/hr/payroll/settings", "Settings", "Hr", "hr.payroll.settings", "hr", 20),

        // On its own in the sidebar: a workspace can have Checkoff without HR.
        Create(CheckoffId, null, null, "hr-checkoff", "Checkoff", "Manage employer checkoff batches.", "/checkoff/batches", "FactCheck", "Sidebar", "checkoff.view", "checkoff", 25),
        Create("01a2ad74-cd0c-7e48-a92e-f3af6247c45a", CheckoffId, null, "checkoff-employers", "Employers", "Employers, their members, and what they owe.", "/checkoff/employers", "Business", "Checkoff", "checkoff.view", "checkoff", 10),
        Create("01a2b317-6d5a-7031-9084-e07e2c4e9a60", CheckoffId, null, "checkoff-reversals", "Reversal Requests", "Approve or reject reversals others asked for.", "/checkoff/reversals", "Undo", "Checkoff", null, "checkoff", 20),

        Create(LoansId, null, null, "loans", "Loans", "Loan operations and management.", "/loans", "Money", "Sidebar", null, "loans", 30),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c60101", LoansId, null, "loans-products", "Loan Products", "Manage loan products.", "/loans/products", "Category", "Loans", "products.view", "loans", 10),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c60102", LoansId, null, "loans-applications", "Loan Applications", "Manage loan applications.", "/loans/applications", "Assignment", "Loans", "applications.view", "loans", 20),
        Create("01a2a31f-136d-77c9-8d94-2120ccf86056", LoansId, null, "loan-transactions", "Transactions", "See loan payouts, repayments and recoveries, and reverse mistakes.", "/loans/transactions", "ReceiptLong", "Loans", "applications.view", "loans", 30),
        Create("01a2a31f-136e-7838-91d3-2201bab12bb6", LoansId, null, "loan-reversals", "Reversal Requests", "Approve or reject reversals others asked for.", "/loans/reversals", "Undo", "Loans", null, "loans", 40),

        Create(BankingId, null, null, "banking", "Banking", "Savings and share products.", "/banking", "Savings", "Sidebar", null, "banking", 35),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c11002", BankingId, null, "banking-savings-products", "Savings Products", "Manage savings products.", "/banking/savings-products", "Savings", "Banking", "banking-products.view", "banking", 10),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c11003", BankingId, null, "banking-share-products", "Share Products", "Manage share products.", "/banking/share-products", "PieChart", "Banking", "banking-products.view", "banking", 20),
        Create("01a2a293-b864-7277-b420-e679760028ea", BankingId, null, "banking-transactions", "Transactions", "See what Banking has recorded, and reverse mistakes.", "/banking/transactions", "ReceiptLong", "Banking", "banking-accounts.view", "banking", 30),
        Create("01a2a293-b864-7238-b29b-838a91b6d126", BankingId, null, "banking-reversals", "Reversal Requests", "Approve or reject reversals others asked for.", "/banking/reversals", "Undo", "Banking", null, "banking", 40),

        Create(MembershipId, null, null, "membership", "Membership", "Member onboarding and CRM.", "/membership", "People", "Sidebar", null, "membership", 40),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c50101", MembershipId, null, "membership-onboarding", "Member Onboarding", "Onboard new members.", "/membership/onboarding", "PersonAdd", "Membership", null, "membership", 10),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c50102", MembershipId, null, "membership-pending-approvals", "Pending Approvals", "Review and approve pending member applications.", "/membership/pending-approvals", "HowToReg", "Membership", null, "membership", 20),

        Create(AdminId, null, null, "admin", "Admin", "Administrative workspace.", "/admin", "AdminPanelSettings", "Sidebar", null, "core", 100),
        Create("01a26f65-3e3f-7c05-91f6-46a0e3a3e975", AdminId, null, "admin-branches", "Branches", "Branches and the staff assigned to them.", "/admin/branches", "Store", "AdminCenter", "branches.view", "core", 15),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c20102", AdminId, null, "admin-departments", "Departments", "Department catalog and staff grouping.", "/admin/departments", "AccountTree", "AdminCenter", null, "hr", 20),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c20103", AdminId, null, "admin-employees", "Employees", "Staff records and system access.", "/admin/employees", "Badge", "AdminCenter", null, "hr", 30),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c20104", AdminId, null, "admin-menus", "Menus", "Navigation catalog and menu visibility.", "/admin/menus", "MenuOpen", "AdminCenter", null, "iam", 40),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c20107", AdminId, null, "admin-org-settings", "Org Settings", "Tenant-specific configuration surface.", "/admin/org-settings", "Settings", "AdminCenter", null, "core", 50),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c20111", AdminId, null, "admin-iam", "Identity & Access", "Manage users, roles, permissions, and trusted devices.", "/admin/iam", "Group", "AdminCenter", null, "iam", 60),
        Create("01a24b10-3c51-7d2e-9a40-6f2b8c1d0b01", AdminId, null, "admin-sign-in", "Sign-In Directories", "Microsoft directories and Google domains your staff can sign in from.", "/admin/sign-in", "LockPerson", "AdminCenter", "sign_in.view", "iam", 65),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c20110", AdminId, null, "admin-access-catalog", "Access Catalog", "Source-of-truth permission and menu reference data.", "/admin/access-catalog", "LockPerson", "AdminCenter", null, "iam", 70),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c10402", AdminId, null, "admin-payments", "Payments", "Test card and mobile-money payment flows.", "/features/payments", "CreditCard", "AdminCenter", "payments.view", "payments", 80),

        Create(ControlPanelId, null, null, "control-panel", "Control Panel", "Platform management.", "/control-panel", "Dns", "Sidebar", "control_plane.view_tenants", null, 110),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c30101", ControlPanelId, null, "control-panel-tenants", "Tenants", "Manage SaaS tenants.", "/control-panel/tenants", "Business", "ControlPanel", "control_plane.view_tenants", null, 10),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9c30102", ControlPanelId, null, "control-panel-stamps", "Stamps", "Deployment stamps.", "/control-panel/stamps", "Dns", "ControlPanel", "control_plane.view_stamps", null, 20),
        Create("01a2d5f0-6a11-7c30-8f41-2b9e7d1c4a06", ControlPanelId, null, "control-panel-modules", "Modules", "Modules, role templates and feature flags.", "/control-panel/modules", "Apps", "ControlPanel", "control_plane.view_modules", null, 30)
    ];

    private static MenuItem Create(string id, Guid? parentId, Guid? departmentId, string key, string title, string description, string url, string icon, string placement, string? requiredPermissionKey, string? requiredModule, int displayOrder)
        => Create(Guid.Parse(id), parentId, departmentId, key, title, description, url, icon, placement, requiredPermissionKey, requiredModule, displayOrder);

    private static MenuItem Create(Guid id, Guid? parentId, Guid? departmentId, string key, string title, string description, string url, string icon, string placement, string? requiredPermissionKey, string? requiredModule, int displayOrder)
    {
        var menu = MenuItem.Create(parentId, departmentId, key, title, description, url, icon, placement, requiredPermissionKey, requiredModule, displayOrder, "System");
        menu.Id = id;
        menu.TenantId = SeedTenantId;
        menu.CreatedAt = SeedCreatedAt;
        return menu;
    }
}
