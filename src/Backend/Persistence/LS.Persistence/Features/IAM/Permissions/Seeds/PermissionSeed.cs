using LS.Domain.Features.IAM.Permissions.Entities;

namespace LS.Persistence.Features.IAM.Permissions.Seeds;

internal static class PermissionSeed
{
    private static readonly DateTimeOffset SeedCreatedAt = new(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    private static readonly Guid SeedTenantId = new("0194f700-0000-7000-8000-000000000001");

    internal static IReadOnlyList<Permission> Items =>
    [
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10101", "IAM", "users", "view", "View application users."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10102", "IAM", "users", "create", "Create application users."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10103", "IAM", "users", "edit", "Update application users."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10104", "IAM", "users", "deactivate", "Deactivate application users."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10105", "IAM", "users", "manage_roles", "Manage user role assignments."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10106", "IAM", "users", "manage_permissions", "Manage direct user permissions."),
        Create("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a01", "IAM", "sign_in", "view", "View the Microsoft directories and Google domains bound for sign-in."),
        Create("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a02", "IAM", "sign_in", "manage", "Connect and remove Microsoft directories and Google domains for sign-in."),

        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10201", "IAM", "roles", "view", "View platform roles."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10202", "IAM", "roles", "create", "Create platform roles."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10203", "IAM", "roles", "edit", "Update platform roles."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10204", "IAM", "roles", "delete", "Delete platform roles."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10205", "IAM", "roles", "manage_permissions", "Manage role permission assignments."),

        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10301", "HR", "departments", "view", "View departments."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10302", "HR", "departments", "create", "Create departments."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10303", "HR", "departments", "edit", "Update departments."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10304", "HR", "departments", "delete", "Delete departments."),

        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10401", "HR", "employees", "view", "View employees."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10402", "HR", "employees", "create", "Create employees."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10403", "HR", "employees", "edit", "Update employees."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10404", "HR", "employees", "delete", "Delete employees."),

        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10601", "Platform", "menus", "view", "View menu catalog."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10602", "Platform", "menus", "create", "Create menu items."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10603", "Platform", "menus", "edit", "Update menu items."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10604", "Platform", "menus", "delete", "Delete menu items."),

        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10701", "Shared", "payments", "view", "View payment history and provider readiness."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10702", "Shared", "payments", "create", "Initiate payment checkout flows."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10703", "Shared", "payments", "admin", "Manage M-Pesa payment administration actions."),
        Create("01a26f65-3e3a-7018-826e-16f07f739249", "Shared", "branches", "view", "View branches and staff branch assignments."),
        Create("01a26f65-3e3d-7810-8baf-dcca0effcb9b", "Shared", "branches", "manage", "Maintain branches and assign staff to them."),
        Create("01a27cbb-e0aa-7eb6-af67-633d5302bded", "Shared", "tenant-settings", "view", "View organisation settings."),
        Create("01a27cbb-e1f1-7db7-bfa2-9879244f15a4", "Shared", "tenant-settings", "create", "Add organisation settings."),
        Create("01a27cbb-e323-7189-9786-7e80dfe24c25", "Shared", "tenant-settings", "update", "Change organisation settings."),
        Create("01a27cbb-e437-7acd-88c8-31c942383b27", "Shared", "tenant-settings", "delete", "Remove organisation settings."),

        Create("01a20ff5-7ebe-75cc-a91f-a8411f89e7da", "ControlPlane", "control_plane", "view_tenants", "View tenants and their status."),
        Create("01a20ff5-7ec3-7e3e-b946-56071d9d37a4", "ControlPlane", "control_plane", "create_tenants", "Create tenants."),
        Create("01a20ff5-7ec3-7966-9733-057851b1f9a2", "ControlPlane", "control_plane", "edit_tenants", "Update tenant details."),
        Create("01a22f58-ab75-7b53-91ba-ec06f9bba6c6", "ControlPlane", "control_plane", "view_platform_staff", "View platform staff and their permission history."),
        Create("01a22f58-ab7b-7b95-8d2f-03db34e57d12", "ControlPlane", "control_plane", "manage_platform_staff", "Invite platform staff and change their platform permissions."),
        Create("01a24b10-3c51-7d2e-9a40-6f2b8c1d0a03", "ControlPlane", "control_plane", "release_sign_in_binding", "Platform operation: release a workspace's sign-in directory binding."),
        Create("01a22968-42ed-7dae-8b84-7307ad35021f", "ControlPlane", "control_plane", "manage_tenant_administrators", "Invite and re-invite a tenant's administrators."),
        Create("01a20ff5-7ec3-79dc-91b8-0c3e7d5bf784", "ControlPlane", "control_plane", "manage_tenant_lifecycle", "Activate, suspend and complete provisioning of tenants."),
        Create("01a20ff5-7ec3-7b6b-b994-9b7f7b67e508", "ControlPlane", "control_plane", "manage_tenant_modules", "Enable or disable tenant modules."),
        Create("01a2d5f0-6a11-7c30-8f41-2b9e7d1c4a01", "ControlPlane", "control_plane", "view_modules", "View the platform's modules and their catalogue."),
        Create("01a2d5f0-6a11-7c30-8f41-2b9e7d1c4a02", "ControlPlane", "control_plane", "manage_modules", "Change modules, their catalogue, role templates and flags for every workspace."),
        Create("01a20ff5-7ec3-7c2b-9594-ee3ad40a83c3", "ControlPlane", "control_plane", "migrate_tenants", "Move tenants between deployment stamps."),
        Create("01a20ff5-7ec3-70c7-b7a2-e3ca69276903", "ControlPlane", "control_plane", "approve_kyc", "Approve tenant KYC."),
        Create("01a20ff5-7ec3-7a96-9805-bfaf39d16722", "ControlPlane", "control_plane", "view_stamps", "View deployment stamps."),
        Create("01a20ff5-7ec4-73eb-a7f3-04663f7e39a7", "ControlPlane", "control_plane", "manage_stamps", "Create and update deployment stamps."),
        Create("01a20ff5-7ec4-769c-aadc-e19c55133c99", "ControlPlane", "control_plane", "view_audit", "View platform support audit records."),
        Create("01a20ff5-7ec4-7b7f-be38-f75447f401e0", "ControlPlane", "control_plane", "manage_support", "Start and end support impersonation sessions."),
        Create("01a20ff5-7ec4-7cdb-8cc8-0cd7f7ecb4f3", "Dividends", "dividends", "view", "View dividend declarations."),
        Create("01a20ff5-7ec4-7113-a3ae-3c9c907935a7", "Dividends", "dividends", "manage", "Declare dividends and run calculations."),
        Create("01a20ff5-7ec4-77ac-bce3-a53b71c84f75", "Dividends", "dividends", "approve", "Approve declarations and post distributions."),

        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10901", "Membership", "members", "view", "View members."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10902", "Membership", "members", "create", "Create members."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10903", "Membership", "members", "edit", "Update members."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b10904", "Membership", "members", "approve", "Approve member onboarding requests."),

        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b11001", "Loans", "products", "view", "View loan products."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b11002", "Loans", "products", "manage", "Manage loan products."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b11003", "Loans", "applications", "view", "View loan applications."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b11004", "Loans", "applications", "create", "Apply for loans."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b11005", "Loans", "applications", "approve", "Approve loan applications."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b11006", "Loans", "repayments", "create", "Process loan repayments."),

        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b11101", "Accounting", "transactions", "view", "View accounting transactions."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b11102", "Accounting", "transactions", "create", "Post transactions."),
        Create("018fd81d-2c94-7ad0-a4a3-f1edb9b11103", "Accounting", "transactions", "approve", "Approve pending transactions."),
        Create("01a29f73-b0a5-782b-a0b0-50ec52351667", "Accounting", "transactions", "reverse", "Reverse posted journals entered by staff."),
        Create("01a2a22f-776b-7dc6-a923-81df18bb01ec", "Accounting", "transactions", "approve.senior", "Approve journals of any amount as a senior approver."),
        Create("01a2a22f-776b-78aa-96a0-bd4b663c0af8", "Accounting", "journal-approval-policy", "manage", "Set journal approval limits and personal ceilings."),
        Create("01a20921-9d5f-7902-9430-1ce4ec5562c9", "Accounting", "accounting-integrations", "view", "View integration failure summaries."),
        Create("01a20921-9d63-7c8d-91b5-e505e23f0d68", "Accounting", "accounting-integrations", "retry", "Replay failed accounting events."),
        Create("01a2bd10-4c1e-7a31-9f52-6d0b3e8a1c01", "Accounting", "gl-mappings", "view", "View transaction-type GL mappings."),
        Create("01a2bd10-4c1e-7a31-9f52-6d0b3e8a1c02", "Accounting", "gl-mappings", "manage", "Configure transaction-type GL mappings."),
        Create("01a254b2-e040-7376-93b3-8fdd2176fdf6", "Accounting", "financial-years", "close", "Lock and reopen financial years."),
        Create("01a20921-9d63-74bd-aa17-eeb1ba2ffbbc", "Banking", "banking-products", "view", "View banking products."),
        Create("01a20921-9d63-7d98-a492-2aee5ad38552", "Banking", "banking-products", "manage", "Maintain deposit, savings and share products."),
        Create("01a20921-9d63-7191-a608-ae2202a6708a", "Banking", "banking-accounts", "view", "View member banking accounts."),
        Create("01a20921-9d63-7580-9ac2-4f9a9298c180", "Banking", "banking-accounts", "open", "Open member banking accounts."),
        Create("01a20921-9d63-71ea-bb31-1a70f75367d8", "Banking", "banking-transactions", "post", "Post banking transactions."),
        Create("01a2a293-b863-7fa3-8266-fc1215c325aa", "Banking", "banking-transactions", "reverse", "Request reversals of banking transactions."),
        Create("01a2a293-b864-7036-a301-f90c8a75c05d", "Banking", "banking-transactions", "reverse.approve", "Approve or reject reversals of banking transactions."),
        Create("01a20921-9d63-78ec-90da-6e691c73eac8", "Banking", "teller-tills", "manage", "Open and close teller tills."),
        Create("01a20921-9d63-7d8e-939f-6c2960120723", "Banking", "vault-transfers", "create", "Transfer cash from a teller till to the vault."),
        Create("01a20921-9d64-7157-9414-0262f9f8d530", "CheckOff", "checkoff", "view", "View check-off batches and employers."),
        Create("01a20921-9d64-7b09-913d-2e2aeb429c9f", "CheckOff", "checkoff", "prepare", "Prepare and validate check-off batches."),
        Create("01a20921-9d64-79bf-bdb1-7f4b0dd7ff85", "CheckOff", "checkoff", "post", "Post validated check-off deductions."),
        Create("01a2b317-6d59-71cb-890c-545b4cb441ff", "CheckOff", "checkoff", "reverse", "Request reversals of posted deductions and employer payments."),
        Create("01a2b317-6d5a-75f1-8092-17a1d9676e21", "CheckOff", "checkoff", "reverse.approve", "Approve or reject reversals of deductions and employer payments."),
        Create("01a229fb-a490-7f30-8d75-2ab537a3c2b1", "Cutover", "opening-balances", "view", "View opening-balance batches, exceptions and control reports."),
        Create("01a229fb-a490-7add-aea4-aac5ca5ef4bc", "Cutover", "opening-balances", "prepare", "Upload opening-balance batches and run the dry run."),
        Create("01a229fb-a490-764e-88df-3a67106828d4", "Cutover", "opening-balances", "approve", "Approve or reject a validated opening-balance batch (not its preparer)."),
        Create("01a20921-9d64-7425-a488-6ed6904e1fdb", "Loans", "collections", "view", "View collection cases and promises."),
        Create("01a20921-9d64-7399-8bc5-b0fb72d44f60", "Loans", "collections", "manage", "Maintain collection cases, actions and promises."),
        Create("01a20921-9d64-778c-b95e-c79716ba6413", "Loans", "applications", "disburse", "Disburse approved loan applications."),
        Create("01a2a31f-136e-7d22-997a-e6467bbfbbe5", "Loans", "loans-transactions", "reverse", "Request reversals of loan disbursements, repayments and recoveries."),
        Create("01a2a31f-136e-7ca7-83f9-5d042c3e8ea9", "Loans", "loans-transactions", "reverse.approve", "Approve or reject reversals of loan transactions."),
        Create("01a20929-f9a7-7156-a0dd-0d98c3d5a34a", "HR", "hr.payroll", "view", "View payroll periods, summaries, and payslips."),
        Create("01a20929-f9ab-781c-8205-f7e45e20ff03", "HR", "hr.payroll", "run", "Run payroll for a period."),
        Create("01a20929-f9ab-7b37-8add-a1468ed88e5e", "HR", "hr.payroll", "close", "Close a processed payroll period."),
        Create("01a20929-f9ab-7a9e-a2ab-2dc3066cc88b", "HR", "hr.payroll", "settings", "Read and maintain payroll configuration.")
    ];

    private static Permission Create(string id, string context, string resource, string action, string description)
    {
        var permission = Permission.Create(null, context, resource, action, description, "System");
        permission.Id = Guid.Parse(id);
        permission.TenantId = SeedTenantId;
        permission.CreatedAt = SeedCreatedAt;
        permission.SetModule(OwnerModule(context, resource));
        return permission;
    }

    // Platform permissions belong to no module. A new context must be given its module here.
    private static string? OwnerModule(string context, string resource) => context switch
    {
        "ControlPlane" => null,
        "IAM" or "Platform" => "iam",
        "Accounting" => "accounting",
        "Membership" => "membership",
        "Banking" or "Dividends" => "banking",
        "Loans" => "loans",
        "CheckOff" => "checkoff",
        "HR" => "hr",
        "Cutover" => "cutover",
        "Shared" when resource is "payments" => "payments",
        "Shared" when resource is "branches" or "tenant-settings" => "core",
        _ => throw new InvalidOperationException($"Permission '{resource}' in context '{context}' has no module.")
    };
}
