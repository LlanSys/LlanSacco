using System.Reflection;
using System.Text.RegularExpressions;
using FluentAssertions;
using NetArchTest.Rules;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.ControlPlane.Tenants.Contracts.Repositories;
using LS.Domain.Shared;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Tests.Architecture.Features.BoundaryProbe;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace LS.Tests.Architecture;

public sealed class ContextDependencyTests
{
    private const string InfrastructureFeatures = "LS.Infrastructure.Features.";
    private const string DomainFeatures = "LS.Domain.Features.";
    private const string PersistenceFeatures = "LS.Persistence.Features.";

    private static readonly string[] PlatformContexts = ["IAM", "ControlPlane", "Shared"];

    private static readonly Assembly[] FeatureAssemblies =
    [
        AssemblyReferences.Domain, AssemblyReferences.Application, AssemblyReferences.Infrastructure,
        AssemblyReferences.Persistence, AssemblyReferences.Api, AssemblyReferences.SharedKernel,
        AssemblyReferences.SharedKernelValidation
    ];

    // Reviewed platform workflows only. Product features must reach another context's data
    // through that context's application contracts or integration contracts instead.
    private static readonly Dictionary<string, string[]> ForeignUnitOfWorkCallers = new(StringComparer.Ordinal)
    {
        ["IAM"] =
        [
            InfrastructureFeatures + "ControlPlane.Staff.PlatformStaffService",
            InfrastructureFeatures + "ControlPlane.Tenants.CommandHandlers.InviteTenantAdministratorCommandHandler"
        ],
        ["ControlPlane"] =
        [
            InfrastructureFeatures + "Banking.GuarantorReservations.Jobs.TenantGuarantorReservationJob",
            InfrastructureFeatures + "Banking.Savings.Jobs.TenantSavingsInterestJob",
            InfrastructureFeatures + "IAM.Users.Contracts.Implementations.Services.IamAccessActivator",
            InfrastructureFeatures + "Loans.Jobs.TenantLoanInterestJob",
            InfrastructureFeatures + "Shared.Payments.Contracts.Implementations.WebhookWorkspace"
        ]
    };

    private static readonly Dictionary<string, string[]> ForeignPersistenceCallers = new(StringComparer.Ordinal)
    {
        ["IAM"] = [InfrastructureFeatures + "ControlPlane.Staff.PlatformStaffService"]
    };

    [Fact]
    public void Product_Features_Do_Not_Use_Iam_Internals()
    {
        var iamInternals = IamInternalNamespaces();
        var violations = FeatureAssemblies
            .SelectMany(assembly => ProductContexts().SelectMany(context => FindViolations(assembly, context, iamInternals, [])))
            .ToList();

        violations.Should().BeEmpty(because: "product contexts use IAM through stable contracts, never its entities or internals");
    }

    [Fact(Skip = "IAM still depends on HR (and CreateAppUser on Membership): AppUser, sign-in and employee access. " +
        "It works with those modules off; see After this plan in docs/architecture/module-system-adoption-plan.md.")]
    public void Iam_Does_Not_Depend_On_Product_Features()
    {
        var productFeatures = ProductFeatureNamespaces();
        var violations = FeatureAssemblies
            .SelectMany(assembly => FindViolations(assembly, "IAM", productFeatures, []))
            .ToList();

        violations.Should().BeEmpty(because: "IAM is a platform context and works without any product feature");
    }

    [Fact]
    public void Feature_Workflows_Use_Their_Own_Context_Persistence()
    {
        var violations = new List<string>();
        var domainTypes = AssemblyReferences.Domain.GetTypes().Where(type => type.IsInterface).ToArray();
        var domainContexts = GetFeatureContexts(AssemblyReferences.Domain).ToArray();

        foreach (var assembly in new[] { AssemblyReferences.Application, AssemblyReferences.Infrastructure })
        {
            foreach (var context in GetFeatureContexts(assembly))
            {
                foreach (var owner in domainContexts.Where(owner => owner != context))
                {
                    var dataPorts = domainTypes
                        .Where(type => type.Namespace?.StartsWith(DomainFeatures + owner + ".", StringComparison.Ordinal) == true)
                        .Where(type => type.Name.EndsWith("UnitOfWork", StringComparison.Ordinal) ||
                            type.Namespace!.EndsWith(".Contracts.Repositories", StringComparison.Ordinal))
                        .Select(type => type.FullName!)
                        .ToArray();

                    var unitCallers = ForeignUnitOfWorkCallers.GetValueOrDefault(owner) ?? [];
                    var persistenceCallers = ForeignPersistenceCallers.GetValueOrDefault(owner) ?? [];

                    violations.AddRange(FindViolations(assembly, context, dataPorts, unitCallers));
                    violations.AddRange(FindViolations(
                        assembly, context, [PersistenceNamespace(owner)], persistenceCallers));
                }
            }
        }

        violations.Should().BeEmpty(
            because: "cross-context data access belongs behind the owning context or in a named platform workflow");
    }

    [Fact]
    public void Branch_Data_Is_Reached_Only_Through_The_Branch_Directory()
    {
        // Branches belong to Shared (journal controls programme, phase 1). Accounting, Loans and every other context read
        // them through IBranchDirectory, never through Shared's entities, repositories or persistence.
        var violations = FeatureAssemblies
            .SelectMany(assembly => GetFeatureContexts(assembly)
                .Where(context => context != "Shared")
                .SelectMany(context => FindViolations(assembly, context, BranchDataNamespaces, [])))
            .ToList();

        violations.Should().BeEmpty(because: "only the Shared context touches branch data; others use IBranchDirectory");
    }

    [Fact]
    public void Branch_Rule_Detects_Another_Context_Using_Branch_Persistence()
    {
        var violations = FindViolations(ProbeAssembly, "BoundaryProbe", BranchDataNamespaces, []).ToList();

        violations.Should().ContainSingle(violation => violation.StartsWith(typeof(BranchDataProbe).FullName + " ", StringComparison.Ordinal));
    }

    private static readonly string[] BranchDataNamespaces =
    [
        // Other contexts share Shared's persistence helpers (extensions, design-time factories), so only the
        // branch feature's own namespaces are listed.
        DomainFeatures + "Shared.Branches",
        PersistenceFeatures + "Shared.Branches"
    ];

    [Fact]
    public void Banking_Does_Not_Depend_On_Loans()
    {
        // Loans builds on Banking (guarantor reservations, savings), never the reverse, so a SACCO can run Banking without
        // Loans. Contracts they share are Banking's; Loans supplies its rules through Banking contracts such as
        // ISavingsClosureCheck.
        var loans = FeatureAssemblies.Select(assembly => FeatureNamespace(assembly, "Loans").TrimEnd('.')).ToArray();
        var violations = FeatureAssemblies
            .SelectMany(assembly => FindViolations(assembly, "Banking", loans, []))
            .Concat(FindNamespaceViolations(
                AssemblyReferences.Infrastructure, "LS.Infrastructure.Messaging.Consumers.Banking", loans)
                .Select(violation => violation.Message))
            .ToList();

        violations.Should().BeEmpty(because: "the loans module depends on banking, so banking cannot depend on loans");
    }

    [Fact]
    public void Product_Modules_Depend_Only_On_The_Modules_They_Declare()
    {
        // A workspace can have a module without any module it does not depend on, so undeclared use would break there.
        var dependencies = SeededModuleDependencies();
        var products = ProductContexts();
        var violations = new List<string>();

        foreach (var context in products)
        {
            var declared = WithIndirectDependencies(ModuleKeys.Normalize(context), dependencies);
            var undeclared = products
                .Where(other => other != context && !declared.Contains(ModuleKeys.Normalize(other)))
                .SelectMany(other => FeatureAssemblies.Select(assembly => FeatureNamespace(assembly, other).TrimEnd('.')))
                .ToArray();

            violations.AddRange(FeatureAssemblies.SelectMany(assembly => FindViolations(assembly, context, undeclared, [])));
        }

        violations.Should().BeEmpty(because: "a module may use only the modules ModuleDefinitionSeed lists for it");
    }

    [Fact]
    public void Rule_Detects_A_Foreign_Repository_Resolved_Inside_A_Method()
    {
        var fixture = typeof(ForeignRepositoryProbe);
        string[] dependencies = [typeof(ITenantRepository).FullName!];

        FindViolations(fixture.Assembly, "BoundaryProbe", dependencies, []).Should().ContainSingle()
            .Which
            .Should()
            .Contain(fixture.FullName);

        FindViolations(fixture.Assembly, "BoundaryProbe", dependencies, [fixture.FullName!])
            .Should()
            .BeEmpty();
    }

    [Fact]
    public void Iam_Ownership_Rule_Detects_A_Product_Using_Iam_Internals()
    {
        var violations = FindViolations(ProbeAssembly, "BoundaryProbe", IamInternalNamespaces(), []).ToList();

        violations.Should().ContainSingle(violation => violation.StartsWith(typeof(IamEntityProbe).FullName + " ", StringComparison.Ordinal));
        violations.Should().ContainSingle(violation => violation.StartsWith(typeof(IamPersistenceProbe).FullName + " ", StringComparison.Ordinal));
        violations.Should().ContainSingle(violation => violation.StartsWith(typeof(IamInfrastructureProbe).FullName + " ", StringComparison.Ordinal));
        violations.Should().NotContain(violation => violation.StartsWith(typeof(SiblingNamespaceProbe).FullName + " ", StringComparison.Ordinal));
    }

    [Fact]
    public void Iam_Independence_Rule_Detects_A_Product_Feature_Dependency()
    {
        var violations = FindViolations(ProbeAssembly, "BoundaryProbe", ProductFeatureNamespaces(), []).ToList();

        violations.Should().ContainSingle(violation => violation.StartsWith(typeof(ProductFeatureProbe).FullName + " ", StringComparison.Ordinal));
        violations.Should().NotContain(violation => violation.StartsWith(typeof(SiblingNamespaceProbe).FullName + " ", StringComparison.Ordinal));
    }

    [Fact]
    public void Own_Persistence_Rule_Detects_Another_Contexts_Persistence()
    {
        var violations = FindViolations(ProbeAssembly, "BoundaryProbe", [PersistenceNamespace("HR")], []).ToList();

        violations.Should().ContainSingle()
            .Which
            .Should()
            .StartWith(typeof(ForeignPersistenceProbe).FullName + " ");
    }

    private static Assembly ProbeAssembly => typeof(ForeignRepositoryProbe).Assembly;

    private static string[] ProductContexts() => FeatureAssemblies
        .SelectMany(GetFeatureContexts)
        .Except(PlatformContexts, StringComparer.Ordinal)
        .Distinct(StringComparer.Ordinal)
        .ToArray();

    private static string[] ProductFeatureNamespaces()
    {
        var productContexts = ProductContexts();

        return FeatureAssemblies
            .SelectMany(assembly => productContexts.Select(context => FeatureNamespace(assembly, context).TrimEnd('.')))
            .ToArray();
    }

    private static string[] IamInternalNamespaces()
    {
        var iamEntityNamespaces = AssemblyReferences.Domain.GetTypes()
            .Select(type => type.Namespace)
            .OfType<string>()
            .Where(ns => ns.StartsWith(DomainFeatures + "IAM.", StringComparison.Ordinal) &&
                ns.EndsWith(".Entities", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal);

        return iamEntityNamespaces
            .Append(InfrastructureFeatures + "IAM")
            .Append(PersistenceFeatures + "IAM")
            .ToArray();
    }

    private static Dictionary<string, string[]> SeededModuleDependencies()
    {
        using var context = new ControlPlanePostgreSqlDBContext(
            new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql("Host=model-only").Options);

        return context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(ModuleDefinition))!.GetSeedData()
            .ToDictionary(
                row => (string)row[nameof(ModuleDefinition.Key)]!,
                row => (string[])row[nameof(ModuleDefinition.DependencyKeys)]!,
                StringComparer.Ordinal);
    }

    private static HashSet<string> WithIndirectDependencies(string module, Dictionary<string, string[]> dependencies)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Queue<string>(dependencies[module]);

        while (pending.TryDequeue(out var next))
        {
            if (found.Add(next))
            {
                foreach (var dependency in dependencies[next])
                {
                    pending.Enqueue(dependency);
                }
            }
        }

        return found;
    }

    private static string PersistenceNamespace(string context) => PersistenceFeatures + context;

    private static IEnumerable<string> GetFeatureContexts(Assembly assembly)
    {
        var prefix = FeatureNamespace(assembly, string.Empty);

        return assembly.GetTypes()
            .Select(type => type.Namespace)
            .OfType<string>()
            .Where(ns => ns.StartsWith(prefix, StringComparison.Ordinal))
            .Select(ns => ns[prefix.Length..].Split('.')[0])
            .Where(context => context.Length > 0)
            .Distinct(StringComparer.Ordinal);
    }

    private static string FeatureNamespace(Assembly assembly, string context)
    {
        var prefix = assembly.GetName().Name + ".Features.";

        return context.Length == 0 ? prefix : prefix + context + ".";
    }

    private static IEnumerable<string> FindViolations(
        Assembly assembly, string context, string[] dependencies, string[] allowedCallers)
    {
        if (dependencies.Length == 0)
        {
            return [];
        }

        return FindNamespaceViolations(assembly, FeatureNamespace(assembly, context).TrimEnd('.'), dependencies)
            .Where(violation => !allowedCallers.Contains(violation.TypeName.Split('+', '/')[0], StringComparer.Ordinal))
            .Select(violation => violation.Message);
    }

    private static IEnumerable<(string TypeName, string Message)> FindNamespaceViolations(
        Assembly assembly, string contextNamespace, string[] dependencies)
    {
        // NetArchTest matches a dependency by whole namespace segments: "A.IAM" matches A.IAM and A.IAM.*, but not
        // A.IAMX. A dependency ending in a dot matches nothing at all, so a rule given one would always pass.
        var dotted = dependencies.FirstOrDefault(dependency => dependency.EndsWith('.'));

        if (dotted is not null)
        {
            throw new ArgumentException($"Dependency '{dotted}' ends with a dot and would match nothing.", nameof(dependencies));
        }

        var result = Types.InAssembly(assembly)
            .That()
            .ResideInNamespaceMatching("^" + Regex.Escape(contextNamespace) + @"(?:\.|$)")
            .ShouldNot()
            .HaveDependencyOnAny(dependencies)
            .GetResult();

        return (result.FailingTypeNames ?? [])
            .Select(name => (name, $"{name} has a dependency on one of [{string.Join(", ", dependencies)}]"));
    }
}
