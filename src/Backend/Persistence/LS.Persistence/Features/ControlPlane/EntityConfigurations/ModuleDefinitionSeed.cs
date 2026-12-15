using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Persistence.Features.ControlPlane.EntityConfigurations;

/// <summary>
/// LlanSacco's modules and what each one needs. The keys match <c>DeployedModuleManifest.Modules</c>, and the code may only
/// depend on another product area in the direction given here.
/// </summary>
internal static class ModuleDefinitionSeed
{
    private const string CoreKey = "core";

    internal static IReadOnlyList<ModuleDefinition> Items =>
    [
        Create("01a27b72-0e2d-762e-ad8b-e121c60693b3", "core", "Core workspace", "Dashboard, organisation settings and branches."),
        Create("01a27b72-0e2e-7303-baec-e9ce6d614951", "iam", "Identity and access", "Users, roles, permissions, sign-in and navigation."),
        Create("01a27b72-0e2e-720c-99f3-4de724d9d728", "accounting", "Accounting", "Chart of accounts, journals, financial years and reports."),
        Create("01a27b72-0e2e-7121-9b7f-e086ed74ca14", "membership", "Membership", "Member onboarding, approval and records."),
        Create("01a27b72-0e2e-78f8-b8e8-04ea60ea38cd", "banking", "Banking", "Savings, shares, deposits, tellers and dividends.", "accounting", "membership"),
        Create("01a27b72-0e2e-7ed6-aa6e-ce7a2dabdff7", "loans", "Loans", "Loan products, applications, guarantors, repayments and collections.", "accounting", "banking", "membership"),
        Create("01a27b72-0e2e-78f7-8537-4602a504f3f6", "checkoff", "Checkoff", "Employer checkoff batches posted to savings, shares and loans.", "banking", "loans", "membership"),
        Create("01a27b72-0e2e-7185-9a30-00b71cc378dc", "hr", "HR and payroll", "Departments, employees and payroll."),
        Create("01a27b72-0e2e-7889-9e73-b3b80992c511", "cutover", "Data take-on", "Opening balances brought in from the previous system.", "accounting", "banking", "loans", "membership"),
        Create("01a27b72-0e2e-78b5-9a87-be6d0a00259c", "payments", "Payments", "Payment history, checkout and provider administration."),
        Create("01a27b72-0e2e-7930-ac37-786b657effff", "showcase", "Feature showcase", "Sample pages that show what the platform can do.")
    ];

    // Every module needs the core workspace, which each workspace always has.
    private static ModuleDefinition Create(string id, string key, string name, string description, params string[] dependencies) => new()
    {
        Id = Guid.Parse(id),
        Key = key,
        Name = name,
        Description = description,
        DependencyKeys = key == CoreKey ? [] : [CoreKey, .. dependencies],
        CreatedBy = ICurrentActorProvider.SystemActor,
        CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
    };
}
