using LS.Domain.Features.Shared.Branches.Contracts.Repositories;

namespace LS.Tests.Architecture.Features.BoundaryProbe;

/// <summary>A deliberate use of Shared's branch persistence from another context, used to prove the branch rule detects it.</summary>
internal static class BranchDataProbe
{
    internal static object? Resolve(IServiceProvider services) => services.GetService(typeof(IBranchRepository));
}
