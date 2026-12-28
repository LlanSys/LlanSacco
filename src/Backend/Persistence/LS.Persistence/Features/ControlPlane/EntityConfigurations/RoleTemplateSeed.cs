using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Persistence.Features.ControlPlane.EntityConfigurations;

/// <summary>
/// The SACCO job roles agreed in the module adoption plan (appendix). Whoever prepares something does not approve it, so no
/// template holds both halves of such a pair, counting optional permissions (<c>RoleTemplateSeedTests_PostgreSql</c>). A title
/// is the name workspaces already use for that role, so existing roles can be linked by name.
/// When a template changes, raise its version.
/// </summary>
internal static class RoleTemplateSeed
{
    internal static IReadOnlyList<ModuleCatalogueEntry> Items =>
    [
        Create(
            "01a27c39-ee18-76c1-88f1-7c3a49e84911",
            "employee",
            "Employee (General)",
            "core",
            required: [],
            optional: []),

        Create(
            "01a27c39-ee19-7f53-9f75-cc59df62c239",
            "membership-officer",
            "Membership Officer",
            "membership",
            required: ["members.view", "members.create", "members.edit"],
            optional: []),

        Create(
            "01a27c39-ee19-74ed-9931-8062e8771de1",
            "compliance-officer",
            "Compliance Officer",
            "membership",
            required: ["members.view"],
            optional: ["banking-accounts.view", "applications.view", "transactions.view"]),

        Create(
            "01a27c39-ee19-7519-b991-33b48f519aaf",
            "branch-manager",
            "Branch Manager",
            "banking",
            required: [
                "members.view", "members.approve", "banking-accounts.view", "banking-products.view", "teller-tills.manage",
                "vault-transfers.create", "banking-transactions.reverse.approve", "transactions.view", "branches.view"
            ],
            optional: ["applications.view", "collections.view"],
            version: 2),

        Create(
            "01a27c39-ee19-76b6-81b9-28012b223ffa",
            "teller",
            "Teller",
            "banking",
            required: ["members.view", "banking-accounts.view", "banking-transactions.post", "banking-transactions.reverse"],
            optional: ["repayments.create"],
            version: 2),

        Create(
            "01a27c39-ee19-7d56-a10d-3c6c550b3902",
            "fosa-officer",
            "FOSA Officer",
            "banking",
            required: [
                "members.view", "banking-products.view", "banking-accounts.view", "banking-accounts.open",
                "banking-transactions.post", "banking-transactions.reverse"
            ],
            optional: [],
            version: 2),

        Create(
            "01a27c39-ee19-74e4-aae1-7cbf17b01e3d",
            "operations-manager",
            "Operations Manager",
            "banking",
            required: [
                "members.view", "banking-products.view", "banking-products.manage", "banking-accounts.view",
                "teller-tills.manage", "banking-transactions.reverse.approve"
            ],
            optional: ["products.view", "products.manage"],
            version: 2),

        Create(
            "01a27c39-ee19-7f49-8ce2-e63681eb58d1",
            "treasurer",
            "Treasurer",
            "banking",
            required: ["transactions.view", "dividends.view", "banking-accounts.view"],
            optional: ["applications.view", "collections.view", "checkoff.view"]),

        Create(
            "01a27c39-ee19-77bb-a55c-0e1016aec8f6",
            "board-member",
            "Board Member",
            "banking",
            required: ["dividends.view", "dividends.approve", "transactions.view"],
            optional: ["applications.view"]),

        Create(
            "01a27c39-ee19-75e2-b3dd-f84b8bbb2f77",
            "credit-officer",
            "Credit Officer",
            "loans",
            required: [
                "members.view", "products.view", "applications.view", "applications.create", "collections.view",
                "banking-accounts.view"
            ],
            optional: []),

        Create(
            "01a27c39-ee19-7c31-be8f-0ee3847ad365",
            "credit-committee",
            "Credit Committee Member",
            "loans",
            required: ["members.view", "products.view", "applications.view", "applications.approve"],
            optional: []),

        Create(
            "01a27c39-ee19-735c-87a0-5a78ce4b0d28",
            "loan-disbursement-officer",
            "Loan Disbursement Officer",
            "loans",
            required: ["applications.view", "applications.disburse", "loans-transactions.reverse", "banking-accounts.view"],
            optional: [],
            version: 2),

        Create(
            "01a27c39-ee19-7937-a549-a739d7f66987",
            "collections-officer",
            "Collections Officer",
            "loans",
            required: [
                "members.view", "applications.view", "collections.view", "collections.manage", "repayments.create",
                "loans-transactions.reverse"
            ],
            optional: [],
            version: 2),

        Create(
            "01a27c39-ee19-7c99-81ba-c7aed5503da0",
            "accountant",
            "Accountant",
            "accounting",
            required: [
                "transactions.view", "transactions.create", "transactions.reverse", "gl-mappings.view", "gl-mappings.manage",
                "accounting-integrations.view", "accounting-integrations.retry"
            ],
            optional: [
                "checkoff.view", "checkoff.prepare", "opening-balances.view", "opening-balances.prepare", "dividends.view",
                "dividends.manage", "checkoff.reverse"
            ],
            version: 3),

        Create(
            "01a27c39-ee19-7e53-b958-e9e20829a57c",
            "finance-manager",
            "Finance Manager",
            "accounting",
            required: [
                "transactions.view", "transactions.approve", "transactions.approve.senior", "journal-approval-policy.manage",
                "financial-years.close", "gl-mappings.view", "accounting-integrations.view", "branches.view"
            ],
            optional: [
                "opening-balances.view", "opening-balances.approve", "checkoff.view", "checkoff.post", "dividends.view",
                "hr.payroll.view", "loans-transactions.reverse.approve", "checkoff.reverse.approve"
            ],
            version: 4),

        Create(
            "01a27c39-ee19-7f4e-996e-346b76ce22b4",
            "auditor",
            "Internal Auditor",
            "accounting",
            required: ["transactions.view", "gl-mappings.view", "accounting-integrations.view", "branches.view"],
            optional: [
                "members.view", "banking-products.view", "banking-accounts.view", "dividends.view", "products.view",
                "applications.view", "collections.view", "checkoff.view", "opening-balances.view", "employees.view",
                "hr.payroll.view"
            ]),

        Create(
            "01a27c39-ee19-7271-875d-5cd2007b0259",
            "hr-officer",
            "HR Officer",
            "hr",
            required: [
                "departments.view", "departments.create", "departments.edit", "departments.delete", "employees.view",
                "employees.create", "employees.edit", "employees.delete"
            ],
            optional: []),

        Create(
            "01a27c39-ee19-7c9d-87b8-b9b886d48670",
            "payroll-officer",
            "Payroll Officer",
            "hr",
            required: ["employees.view", "hr.payroll.view", "hr.payroll.run"],
            optional: []),

        Create(
            "01a27c39-ee19-79ab-8b02-d278626da34a",
            "payroll-approver",
            "Payroll Approver",
            "hr",
            required: ["employees.view", "hr.payroll.view", "hr.payroll.close", "hr.payroll.settings"],
            optional: [])
    ];

    private static ModuleCatalogueEntry Create(string id, string key, string title, string module, string[] required, string[] optional, int version = 1) => new()
    {
        Id = Guid.Parse(id),
        ModuleKey = module,
        Key = key,
        Title = title,
        Kind = ModuleCatalogueKind.RoleTemplate,
        ShowInNavigation = false,
        PermissionKeys = required,
        OptionalPermissionKeys = optional,
        Version = version,
        CreatedBy = ICurrentActorProvider.SystemActor,
        CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
    };
}
