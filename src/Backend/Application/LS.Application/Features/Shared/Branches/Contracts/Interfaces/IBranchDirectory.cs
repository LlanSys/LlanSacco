using LS.Application.Features.Shared.Branches.Contracts.Dtos;

namespace LS.Application.Features.Shared.Branches.Contracts.Interfaces;

/// <summary>
/// Shared-owned branch reads for every other context, which never touch Shared persistence. Everything is for the current
/// workspace.
/// </summary>
public interface IBranchDirectory
{
    Task<IReadOnlyList<BranchSummary>> ListActiveAsync(CancellationToken cancellationToken);

    /// <summary>Every branch, active ones first. For reading history; new entries use active branches only.</summary>
    Task<IReadOnlyList<BranchSummary>> ListAllAsync(CancellationToken cancellationToken);

    Task<bool> IsActiveAsync(Guid branchId, CancellationToken cancellationToken);

    /// <summary>The ids among <paramref name="branchIds"/> that are unknown in this workspace or deactivated.</summary>
    Task<IReadOnlyCollection<Guid>> FindUnusableAsync(IReadOnlyCollection<Guid> branchIds, CancellationToken cancellationToken);

    /// <summary>The branches a staff user (IAM user id) is assigned to, active or not.</summary>
    Task<IReadOnlyList<AssignedBranch>> GetUserBranchesAsync(string userId, CancellationToken cancellationToken);

    Task<BranchSummary?> GetHeadOfficeAsync(CancellationToken cancellationToken);

    /// <summary>The given branches, keyed by id, active or not. Unknown ids are left out.</summary>
    Task<IReadOnlyDictionary<Guid, BranchSummary>> GetAsync(IReadOnlyCollection<Guid> branchIds, CancellationToken cancellationToken);
}
