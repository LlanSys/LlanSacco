using LS.Application.Features.Shared.Branches.Contracts.Dtos;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Tests.Integration.TestFixtures;

/// <summary>
/// A branch directory for tests that wire services by hand without the Shared context: every branch counts as active.
/// Branch checks themselves are covered by BranchTests_PostgreSql against the real directory.
/// </summary>
internal sealed class AnyBranchIsActive : IBranchDirectory
{
    public static IServiceCollection Register(IServiceCollection services) =>
        services.AddSingleton<IBranchDirectory, AnyBranchIsActive>();

    public Task<IReadOnlyList<BranchSummary>> ListActiveAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<BranchSummary>>([]);

    public Task<IReadOnlyList<BranchSummary>> ListAllAsync(CancellationToken cancellationToken) => ListActiveAsync(cancellationToken);

    public Task<bool> IsActiveAsync(Guid branchId, CancellationToken cancellationToken) => Task.FromResult(true);

    public Task<IReadOnlyCollection<Guid>> FindUnusableAsync(IReadOnlyCollection<Guid> branchIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyCollection<Guid>>([]);

    public Task<IReadOnlyList<AssignedBranch>> GetUserBranchesAsync(string userId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AssignedBranch>>([]);

    public Task<BranchSummary?> GetHeadOfficeAsync(CancellationToken cancellationToken) => Task.FromResult<BranchSummary?>(null);

    public Task<IReadOnlyDictionary<Guid, BranchSummary>> GetAsync(IReadOnlyCollection<Guid> branchIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, BranchSummary>>(new Dictionary<Guid, BranchSummary>());
}
