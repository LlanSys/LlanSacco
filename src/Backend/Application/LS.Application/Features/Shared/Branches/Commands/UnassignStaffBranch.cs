using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Domain.Features.Shared.Branches.Entities;
using LS.Domain.Features.Shared.Branches.Enums;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Shared.Branches.Commands;

/// <summary>Removes a staff user from a branch by soft delete, and records the change.</summary>
// Staff branches are read fresh (uncached), so nothing needs invalidating.
public sealed record UnassignStaffBranchCommand(string UserId, Guid BranchId)
    : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class UnassignStaffBranchCommandHandler(
    ISharedUnitOfWork unitOfWork,
    IStaffUserDirectory staffUsers,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts) : IRequestHandler<UnassignStaffBranchCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(UnassignStaffBranchCommand request, CancellationToken cancellationToken)
    {
        var actor = actorProvider.ActorId;
        var userId = request.UserId.Trim();
        var refusal = await StaffAssignmentGuard.CheckAsync(staffUsers, userId, actor, cancellationToken).ConfigureAwait(false);

        if (refusal is not null)
        {
            return AppResponses.Failure<bool>(refusal);
        }

        var assignment = await unitOfWork.StaffBranchAssignmentRepository
            .FirstOrDefaultAsync(a => a.UserId == userId && a.BranchId == request.BranchId, cancellationToken)
            .ConfigureAwait(false);

        if (assignment is null)
        {
            return AppResponses.NotFound<bool>("This user is not assigned to that branch.");
        }

        assignment.MarkAsDeleted(actor);
        await unitOfWork.StaffBranchAssignmentRepository.UpdateAsync(assignment, cancellationToken).ConfigureAwait(false);
        await unitOfWork.StaffBranchAssignmentChangeRepository.CreateAsync(
            StaffBranchAssignmentChange.Record(
                tenantProvider.TenantId, userId, request.BranchId, StaffBranchAssignmentChangeKind.Unassigned, actor),
            cancellationToken)
            .ConfigureAwait(false);

        try
        {
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<bool>("This user's branches were changed by someone else. Reload and try again.");
        }

        return AppResponses.Success("Branch assignment removed.", true);
    }
}
