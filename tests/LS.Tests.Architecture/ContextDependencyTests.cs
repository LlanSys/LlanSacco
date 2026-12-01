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
    public void Rule_Detects_A_Foreign_Repository_Resolved_Inside_A_Method()
    {
        var fixture = typeof(ForeignRepositoryProbe);
        string[] dependencies = [typeof(ITenantRepository).FullName!];

        FindViolations(fixture.Assembly, "BoundaryProbe", dependencies, []).Should().ContainSingle()
            .Which.Should().Contain(fixture.FullName);

        FindViolations(fixture.Assembly, "BoundaryProbe", dependencies, [fixture.FullName!])
            .Should().BeEmpty();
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

        var contextNamespace = FeatureNamespace(assembly, context).TrimEnd('.');
        var result = Types.InAssembly(assembly)
            .That()
            .ResideInNamespaceMatching("^" + Regex.Escape(contextNamespace) + @"(?:\.|$)")
            .ShouldNot()
            .HaveDependencyOnAny(dependencies)
            .GetResult();

        return (result.FailingTypeNames ?? [])
            .Where(name => !allowedCallers.Contains(name.Split('+', '/')[0], StringComparer.Ordinal))
            .Select(name => $"{name} has a dependency on one of [{string.Join(", ", dependencies)}]");
    }
}
