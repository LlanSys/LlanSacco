using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Domain.Features.Shared.Branches.Entities;
using LS.Domain.Features.Shared.Branches.Enums;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Shared.Branches.Commands;

/// <summary>Makes one of a staff user's active branches their primary branch, and records the change.</summary>
// Staff branches are read fresh (uncached), so nothing needs invalidating.
public sealed record SetPrimaryStaffBranchCommand(string UserId, Guid BranchId)
    : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class SetPrimaryStaffBranchCommandHandler(
    ISharedUnitOfWork unitOfWork,
    IStaffUserDirectory staffUsers,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts) : IRequestHandler<SetPrimaryStaffBranchCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(SetPrimaryStaffBranchCommand request, CancellationToken cancellationToken)
    {
        var actor = actorProvider.ActorId;
        var userId = request.UserId.Trim();
        var refusal = await StaffAssignmentGuard.CheckAsync(staffUsers, userId, actor, cancellationToken).ConfigureAwait(false);

        if (refusal is not null)
        {
            return AppResponses.Failure<bool>(refusal);
        }

        var current = await unitOfWork.StaffBranchAssignmentRepository
            .ListAsync(query => query.Where(assignment => assignment.UserId == userId), cancellationToken)
            .ConfigureAwait(false);

        var target = current.FirstOrDefault(assignment => assignment.BranchId == request.BranchId);

        if (target is null)
        {
            return AppResponses.NotFound<bool>("This user is not assigned to that branch.");
        }

        if (target.IsPrimary)
        {
            return AppResponses.Success("This is already the user's primary branch.", true);
        }

        if (!await unitOfWork.BranchRepository
            .AnyAsync(branch => branch.Id == request.BranchId && branch.IsActive, cancellationToken)
            .ConfigureAwait(false))
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule("An inactive branch cannot be a primary branch."));
        }

        var tenantId = tenantProvider.TenantId;
        var previous = current.FirstOrDefault(assignment => assignment.IsPrimary);

        try
        {
            await unitOfWork.ExecuteInTransactionAsync(
                async () =>
                {
                    if (previous is not null)
                    {
                        previous.SetPrimary(false, actor);
                        await unitOfWork.StaffBranchAssignmentRepository.UpdateAsync(previous, cancellationToken).ConfigureAwait(false);
                        await unitOfWork.StaffBranchAssignmentChangeRepository.CreateAsync(
                            StaffBranchAssignmentChange.Record(
                                tenantId, userId, previous.BranchId, StaffBranchAssignmentChangeKind.NoLongerPrimary, actor),
                            cancellationToken)
                            .ConfigureAwait(false);

                        // The one-primary index is checked per statement, so the old flag must be cleared first.
                        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
                    }

                    target.SetPrimary(true, actor);
                    await unitOfWork.StaffBranchAssignmentRepository.UpdateAsync(target, cancellationToken).ConfigureAwait(false);
                    await unitOfWork.StaffBranchAssignmentChangeRepository.CreateAsync(
                        StaffBranchAssignmentChange.Record(
                            tenantId, userId, target.BranchId, StaffBranchAssignmentChangeKind.MadePrimary, actor),
                        cancellationToken)
                        .ConfigureAwait(false);

                    return true;
                },
                cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<bool>("This user's branches were changed by someone else. Reload and try again.");
        }

        return AppResponses.Success("Primary branch changed.", true);
    }
}
