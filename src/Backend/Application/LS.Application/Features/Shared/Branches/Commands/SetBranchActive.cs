using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Shared.Branches.Mappings;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Branches.Dtos;
using MediatR;

namespace LS.Application.Features.Shared.Branches.Commands;

/// <summary>
/// Deactivates or reactivates a branch. A deactivated branch keeps its history and staff assignments, but no new journal
/// line or assignment can use it. The head office cannot be deactivated.
/// </summary>
// Branch lists are read fresh (uncached), so nothing needs invalidating.
public sealed record SetBranchActiveCommand(Guid BranchId, bool IsActive)
    : IRequest<AppResponse<BranchResponse>>, INoCacheInvalidation;

internal sealed class SetBranchActiveCommandHandler(ISharedUnitOfWork unitOfWork, ICurrentActorProvider actorProvider)
    : IRequestHandler<SetBranchActiveCommand, AppResponse<BranchResponse>>
{
    public async Task<AppResponse<BranchResponse>> Handle(SetBranchActiveCommand request, CancellationToken cancellationToken)
    {
        var branch = await unitOfWork.BranchRepository.FindByIdAsync(request.BranchId, cancellationToken).ConfigureAwait(false);

        if (branch is null)
        {
            return AppResponses.NotFound<BranchResponse>("Branch not found.");
        }

        if (branch.IsActive == request.IsActive)
        {
            return AppResponses.Success(request.IsActive ? "Branch is already active." : "Branch is already inactive.", branch.ToResponse());
        }

        if (!request.IsActive && branch.IsHeadOffice)
        {
            return AppResponses.Failure<BranchResponse>(
                AppError.BusinessRule("The head office cannot be deactivated. Make another branch the head office first."));
        }

        if (request.IsActive)
        {
            branch.Reactivate(actorProvider.ActorId);
        }
        else
        {
            branch.Deactivate(actorProvider.ActorId);
        }

        await unitOfWork.BranchRepository.UpdateAsync(branch, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        return AppResponses.Success(request.IsActive ? "Branch reactivated." : "Branch deactivated.", branch.ToResponse());
    }
}
