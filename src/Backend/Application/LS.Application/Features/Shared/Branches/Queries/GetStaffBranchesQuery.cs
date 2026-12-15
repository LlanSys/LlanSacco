using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Domain.Features.Shared.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Branches.Dtos;
using MediatR;

namespace LS.Application.Features.Shared.Branches.Queries;

/// <summary>A staff user's current branches and the most recent changes to them.</summary>
public sealed record GetStaffBranchesQuery(string UserId) : IRequest<AppResponse<StaffBranchesResponse>>, IUncachedQuery
{
    public const int HistoryLimit = 50;

    string IUncachedQuery.CacheBypassReason => "Branch assignments are access data and are read fresh.";
}

internal sealed class GetStaffBranchesQueryHandler(ISharedUnitOfWork unitOfWork, IStaffUserDirectory staffUsers)
    : IRequestHandler<GetStaffBranchesQuery, AppResponse<StaffBranchesResponse>>
{
    public async Task<AppResponse<StaffBranchesResponse>> Handle(GetStaffBranchesQuery request, CancellationToken cancellationToken)
    {
        var userId = request.UserId.Trim();

        var assignments = await unitOfWork.StaffBranchAssignmentRepository
            .ListAsync(query => query.Where(assignment => assignment.UserId == userId), cancellationToken)
            .ConfigureAwait(false);

        var history = await unitOfWork.StaffBranchAssignmentChangeRepository
            .ListAsync(
                query => query
                    .Where(change => change.UserId == userId)
                    .OrderByDescending(change => change.ChangedAt)
                    .Take(GetStaffBranchesQuery.HistoryLimit),
                cancellationToken)
            .ConfigureAwait(false);

        var branchIds = assignments.Select(a => a.BranchId).Concat(history.Select(h => h.BranchId)).Distinct().ToArray();
        var branches = await unitOfWork.BranchRepository
            .ListAsync(query => query.Where(branch => branchIds.Contains(branch.Id)), cancellationToken)
            .ConfigureAwait(false);

        var names = await staffUsers
            .GetNamesAsync([.. history.Select(change => change.ChangedBy).Distinct(StringComparer.Ordinal)], cancellationToken)
            .ConfigureAwait(false);

        var byId = branches.ToDictionary(branch => branch.Id);

        IReadOnlyList<StaffBranchAssignmentResponse> current =
        [
            .. assignments
                .Where(assignment => byId.ContainsKey(assignment.BranchId))
                .Select(assignment =>
                {
                    var branch = byId[assignment.BranchId];
                    return new StaffBranchAssignmentResponse(
                        branch.Id, branch.Code, branch.Name, branch.IsActive, assignment.IsPrimary, assignment.CreatedAt);
                })
                .OrderByDescending(assignment => assignment.IsPrimary)
                .ThenBy(assignment => assignment.BranchName, StringComparer.OrdinalIgnoreCase)
        ];

        IReadOnlyList<StaffBranchAssignmentChangeResponse> changes =
        [
            .. history
                .Where(change => byId.ContainsKey(change.BranchId))
                .Select(change =>
                {
                    var branch = byId[change.BranchId];
                    return new StaffBranchAssignmentChangeResponse(
                        branch.Id,
                        branch.Code,
                        branch.Name,
                        change.Kind.ToString(),
                        names.GetValueOrDefault(change.ChangedBy, change.ChangedBy),
                        change.ChangedAt);
                })
        ];

        return AppResponses.Success(new StaffBranchesResponse(userId, current, changes));
    }
}
