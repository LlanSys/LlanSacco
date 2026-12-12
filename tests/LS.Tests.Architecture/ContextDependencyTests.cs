using System.Reflection;
using System.Text.RegularExpressions;
using FluentAssertions;
using NetArchTest.Rules;
using LS.Domain.Features.ControlPlane.Tenants.Contracts.Repositories;
using LS.Tests.Architecture.Features.BoundaryProbe;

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
            InfrastructureFeatures + "IAM.Users.Contracts.Implementations.Services.IamAccessActivator"
        ]
    };

    private static readonly Dictionary<string, string[]> ForeignPersistenceCallers = new(StringComparer.Ordinal)
    {
        ["IAM"] = [InfrastructureFeatures + "ControlPlane.Staff.PlatformStaffService"]
    };

    [Fact]
    public void Platform_And_Product_Features_Respect_Iam_Ownership()
    {
        var productContexts = FeatureAssemblies
            .SelectMany(GetFeatureContexts)
            .Except(PlatformContexts, StringComparer.Ordinal)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var productFeaturePrefixes = FeatureAssemblies
            .SelectMany(assembly => productContexts.Select(context => FeatureNamespace(assembly, context)))
            .ToArray();

        var iamEntityPrefixes = AssemblyReferences.Domain.GetTypes()
            .Select(type => type.Namespace)
            .OfType<string>()
            .Where(ns => ns.StartsWith(DomainFeatures + "IAM.", StringComparison.Ordinal) &&
                ns.EndsWith(".Entities", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .Select(ns => ns + ".");

        var iamInternals = iamEntityPrefixes
            .Append(InfrastructureFeatures + "IAM.")
            .Append(PersistenceFeatures + "IAM.")
            .ToArray();

        var violations = new List<string>();

        foreach (var assembly in FeatureAssemblies)
        {
            violations.AddRange(FindViolations(assembly, "IAM", productFeaturePrefixes, []));

            foreach (var context in productContexts)
            {
                violations.AddRange(FindViolations(assembly, context, iamInternals, []));
            }
        }

        violations.Should().BeEmpty(
            because: "product contexts use IAM through stable contracts and IAM is independent of product features");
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
                        assembly, context, [PersistenceFeatures + owner + "."], persistenceCallers));
                }
            }
        }

        violations.Should().BeEmpty(
            because: "cross-context data access belongs behind the owning context or in a named platform workflow");
    }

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
