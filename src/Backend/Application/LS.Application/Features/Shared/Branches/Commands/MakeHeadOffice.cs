using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Shared.Branches.Mappings;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Branches.Dtos;
using MediatR;

namespace LS.Application.Features.Shared.Branches.Commands;

/// <summary>Moves the head office to another active branch, in one transaction.</summary>
// Branch lists are read fresh (uncached), so nothing needs invalidating.
public sealed record MakeHeadOfficeCommand(Guid BranchId)
    : IRequest<AppResponse<BranchResponse>>, INoCacheInvalidation;

internal sealed class MakeHeadOfficeCommandHandler(
    ISharedUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts) : IRequestHandler<MakeHeadOfficeCommand, AppResponse<BranchResponse>>
{
    public async Task<AppResponse<BranchResponse>> Handle(MakeHeadOfficeCommand request, CancellationToken cancellationToken)
    {
        var branch = await unitOfWork.BranchRepository.FindByIdAsync(request.BranchId, cancellationToken).ConfigureAwait(false);

        if (branch is null)
        {
            return AppResponses.NotFound<BranchResponse>("Branch not found.");
        }

        if (branch.IsHeadOffice)
        {
            return AppResponses.Success("This branch is already the head office.", branch.ToResponse());
        }

        if (!branch.IsActive)
        {
            return AppResponses.Failure<BranchResponse>(
                AppError.BusinessRule("An inactive branch cannot be the head office. Reactivate it first."));
        }

        var current = await unitOfWork.BranchRepository
            .FirstOrDefaultAsync(other => other.IsHeadOffice, cancellationToken)
            .ConfigureAwait(false);

        var actor = actorProvider.ActorId;

        try
        {
            await unitOfWork.ExecuteInTransactionAsync(
                async () =>
                {
                    if (current is not null)
                    {
                        current.StopBeingHeadOffice(actor);
                        await unitOfWork.BranchRepository.UpdateAsync(current, cancellationToken).ConfigureAwait(false);

                        // The unique head-office index is checked per statement, so the old flag must be cleared first.
                        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
                    }

                    branch.MakeHeadOffice(actor);
                    await unitOfWork.BranchRepository.UpdateAsync(branch, cancellationToken).ConfigureAwait(false);
                    return true;
                },
                cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<BranchResponse>("The head office was changed by someone else. Reload and try again.");
        }

        return AppResponses.Success("Head office changed.", branch.ToResponse());
    }
}
