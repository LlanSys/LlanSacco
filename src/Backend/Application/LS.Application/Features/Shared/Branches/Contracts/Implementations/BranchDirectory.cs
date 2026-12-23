using LS.Application.Features.Shared.Branches.Contracts.Dtos;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using LS.Domain.Features.Shared.Contracts;

namespace LS.Application.Features.Shared.Branches.Contracts.Implementations;

internal sealed class BranchDirectory(ISharedUnitOfWork unitOfWork) : IBranchDirectory
{
    public async Task<IReadOnlyList<BranchSummary>> ListActiveAsync(CancellationToken cancellationToken) =>
        await unitOfWork.BranchRepository
            .ListAsync(
                query => query
                    .Where(branch => branch.IsActive)
                    .OrderByDescending(branch => branch.IsHeadOffice)
                    .ThenBy(branch => branch.Name)
                    .Select(branch => new BranchSummary(branch.Id, branch.Code, branch.Name, branch.IsHeadOffice, branch.IsActive)),
                cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<BranchSummary>> ListAllAsync(CancellationToken cancellationToken) =>
        await unitOfWork.BranchRepository
            .ListAsync(
                query => query
                    .OrderByDescending(branch => branch.IsActive)
                    .ThenByDescending(branch => branch.IsHeadOffice)
                    .ThenBy(branch => branch.Name)
                    .Select(branch => new BranchSummary(branch.Id, branch.Code, branch.Name, branch.IsHeadOffice, branch.IsActive)),
                cancellationToken)
            .ConfigureAwait(false);

    public Task<bool> IsActiveAsync(Guid branchId, CancellationToken cancellationToken) =>
        unitOfWork.BranchRepository.AnyAsync(branch => branch.Id == branchId && branch.IsActive, cancellationToken);

    public async Task<IReadOnlyCollection<Guid>> FindUnusableAsync(
        IReadOnlyCollection<Guid> branchIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(branchIds);

        if (branchIds.Count == 0)
        {
            return [];
        }

        var ids = branchIds.Distinct().ToArray();
        var active = await unitOfWork.BranchRepository
            .ListAsync(
                query => query.Where(branch => ids.Contains(branch.Id) && branch.IsActive).Select(branch => branch.Id),
                cancellationToken)
            .ConfigureAwait(false);

        return [.. ids.Except(active)];
    }

    public async Task<IReadOnlyList<AssignedBranch>> GetUserBranchesAsync(string userId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var assignments = await unitOfWork.StaffBranchAssignmentRepository
            .ListAsync(
                query => query
                    .Where(assignment => assignment.UserId == userId)
                    .Select(assignment => new { assignment.BranchId, assignment.IsPrimary }),
                cancellationToken)
            .ConfigureAwait(false);

        if (assignments.Count == 0)
        {
            return [];
        }

        var ids = assignments.Select(assignment => assignment.BranchId).ToArray();
        var branches = await unitOfWork.BranchRepository
            .ListAsync(query => query.Where(branch => ids.Contains(branch.Id)), cancellationToken)
            .ConfigureAwait(false);

        var byId = branches.ToDictionary(branch => branch.Id);

        return
        [
            .. assignments
                .Where(assignment => byId.ContainsKey(assignment.BranchId))
                .Select(assignment =>
                {
                    var branch = byId[assignment.BranchId];
                    return new AssignedBranch(
                        branch.Id, branch.Code, branch.Name, branch.IsHeadOffice, branch.IsActive, assignment.IsPrimary);
                })
                .OrderByDescending(branch => branch.IsPrimary)
                .ThenBy(branch => branch.Name, StringComparer.OrdinalIgnoreCase)
        ];
    }

    public Task<BranchSummary?> GetHeadOfficeAsync(CancellationToken cancellationToken) =>
        unitOfWork.BranchRepository.FirstOrDefaultAsync(
            query => query
                .Where(branch => branch.IsHeadOffice)
                .Select(branch => new BranchSummary(branch.Id, branch.Code, branch.Name, branch.IsHeadOffice, branch.IsActive)),
            cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, BranchSummary>> GetAsync(
        IReadOnlyCollection<Guid> branchIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(branchIds);

        if (branchIds.Count == 0)
        {
            return new Dictionary<Guid, BranchSummary>();
        }

        var ids = branchIds.Distinct().ToArray();
        var branches = await unitOfWork.BranchRepository
            .ListAsync(
                query => query
                    .Where(branch => ids.Contains(branch.Id))
                    .Select(branch => new BranchSummary(branch.Id, branch.Code, branch.Name, branch.IsHeadOffice, branch.IsActive)),
                cancellationToken)
            .ConfigureAwait(false);

        return branches.ToDictionary(branch => branch.Id);
    }
}
