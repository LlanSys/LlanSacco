using LS.Domain.Features.ControlPlane.Tenants.Contracts.Repositories;

namespace LS.Tests.Architecture.Features.BoundaryProbe;

/// <summary>A deliberate cross-context dependency, used to prove the boundary rule detects one.</summary>
internal static class ForeignRepositoryProbe
{
    internal static object? Resolve(IServiceProvider services)
    {
        return services.GetService(typeof(ITenantRepository));
    }
}
