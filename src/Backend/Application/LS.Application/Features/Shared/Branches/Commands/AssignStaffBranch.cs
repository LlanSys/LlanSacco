using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Domain.Features.Shared.Branches.Entities;
using LS.Domain.Features.Shared.Branches.Enums;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Branches.Dtos;
using MediatR;

namespace LS.Application.Features.Shared.Branches.Commands;

/// <summary>
/// Assigns a staff user to an active branch. A user's first branch becomes their primary one; asking for primary moves the
/// primary flag from their current primary branch. Every change is recorded.
/// </summary>
// Staff branches are read fresh (uncached), so nothing needs invalidating.
public sealed record AssignStaffBranchCommand(string UserId, AssignStaffBranchRequest Request)
    : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class AssignStaffBranchCommandHandler(
    ISharedUnitOfWork unitOfWork,
    IStaffUserDirectory staffUsers,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts) : IRequestHandler<AssignStaffBranchCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(AssignStaffBranchCommand request, CancellationToken cancellationToken)
    {
        var actor = actorProvider.ActorId;
        var userId = request.UserId.Trim();
        var refusal = await StaffAssignmentGuard.CheckAsync(staffUsers, userId, actor, cancellationToken).ConfigureAwait(false);

        if (refusal is not null)
        {
            return AppResponses.Failure<bool>(refusal);
        }

        var branchId = request.Request.BranchId;
        var branch = await unitOfWork.BranchRepository.FindByIdAsync(branchId, cancellationToken).ConfigureAwait(false);

        if (branch is null)
        {
            return AppResponses.NotFound<bool>("Branch not found.");
        }

        if (!branch.IsActive)
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule("Staff cannot be assigned to an inactive branch."));
        }

        var current = await unitOfWork.StaffBranchAssignmentRepository
            .ListAsync(query => query.Where(assignment => assignment.UserId == userId), cancellationToken)
            .ConfigureAwait(false);

        if (current.Any(assignment => assignment.BranchId == branchId))
        {
            return AppResponses.Conflict<bool>($"This user is already assigned to {branch.Name}.");
        }

        var tenantId = tenantProvider.TenantId;
        var makePrimary = request.Request.IsPrimary || current.Count == 0;
        var previousPrimary = makePrimary ? current.FirstOrDefault(assignment => assignment.IsPrimary) : null;

        try
        {
            await unitOfWork.ExecuteInTransactionAsync(
                async () =>
                {
                    if (previousPrimary is not null)
                    {
                        previousPrimary.SetPrimary(false, actor);
                        await unitOfWork.StaffBranchAssignmentRepository.UpdateAsync(previousPrimary, cancellationToken).ConfigureAwait(false);
                        await unitOfWork.StaffBranchAssignmentChangeRepository.CreateAsync(
                            StaffBranchAssignmentChange.Record(
                                tenantId, userId, previousPrimary.BranchId, StaffBranchAssignmentChangeKind.NoLongerPrimary, actor),
                            cancellationToken)
                            .ConfigureAwait(false);

                        // The one-primary index is checked per statement, so the old flag must be cleared first.
                        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
                    }

                    await unitOfWork.StaffBranchAssignmentRepository.CreateAsync(
                        StaffBranchAssignment.Create(tenantId, userId, branchId, makePrimary, actor),
                        cancellationToken)
                        .ConfigureAwait(false);

                    await unitOfWork.StaffBranchAssignmentChangeRepository.CreateAsync(
                        StaffBranchAssignmentChange.Record(tenantId, userId, branchId, StaffBranchAssignmentChangeKind.Assigned, actor),
                        cancellationToken)
                        .ConfigureAwait(false);

                    if (makePrimary)
                    {
                        await unitOfWork.StaffBranchAssignmentChangeRepository.CreateAsync(
                            StaffBranchAssignmentChange.Record(
                                tenantId, userId, branchId, StaffBranchAssignmentChangeKind.MadePrimary, actor),
                            cancellationToken)
                            .ConfigureAwait(false);
                    }

                    return true;
                },
                cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<bool>("This user's branches were changed by someone else. Reload and try again.");
        }

        return AppResponses.Success($"Assigned to {branch.Name}.", true);
    }
}
