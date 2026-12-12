using LS.Domain.Features.HR.Departments.Entities;
using LS.Persistence.Features.HR.DataContext;

namespace LS.Tests.Architecture.Features.BoundaryProbe;

/// <summary>A deliberate use of a product feature (HR), used to prove the IAM independence rule detects one.</summary>
internal static class ProductFeatureProbe
{
    internal static string Name(Department department) => department.Name;
}

/// <summary>A deliberate use of another context's persistence (HR), used to prove the own-persistence rule detects one.</summary>
internal static class ForeignPersistenceProbe
{
    internal static object? Resolve(IServiceProvider services) => services.GetService(typeof(HrDBContext));
}
