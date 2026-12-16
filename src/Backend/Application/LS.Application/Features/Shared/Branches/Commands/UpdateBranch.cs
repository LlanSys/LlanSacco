using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Shared.Branches.Mappings;
using LS.Domain.Features.Shared.Branches.Entities;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Branches.Dtos;
using MediatR;

namespace LS.Application.Features.Shared.Branches.Commands;

// Branch lists are read fresh (uncached), so nothing needs invalidating.
public sealed record UpdateBranchCommand(Guid BranchId, SaveBranchRequest Request)
    : IRequest<AppResponse<BranchResponse>>, INoCacheInvalidation;

internal sealed class UpdateBranchCommandHandler(
    ISharedUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts) : IRequestHandler<UpdateBranchCommand, AppResponse<BranchResponse>>
{
    public async Task<AppResponse<BranchResponse>> Handle(UpdateBranchCommand request, CancellationToken cancellationToken)
    {
        var branch = await unitOfWork.BranchRepository.FindByIdAsync(request.BranchId, cancellationToken).ConfigureAwait(false);

        if (branch is null)
        {
            return AppResponses.NotFound<BranchResponse>("Branch not found.");
        }

        var code = Branch.NormalizeCode(request.Request.Code);

        if (await unitOfWork.BranchRepository
            .AnyAsync(other => other.Code == code && other.Id != branch.Id, cancellationToken)
            .ConfigureAwait(false))
        {
            return AppResponses.Conflict<BranchResponse>($"A branch with code '{code}' already exists.");
        }

        branch.Rename(code, request.Request.Name, actorProvider.ActorId);
        await unitOfWork.BranchRepository.UpdateAsync(branch, cancellationToken).ConfigureAwait(false);

        try
        {
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            // Either another branch took the code, or someone else changed this branch.
            var codeTaken = await unitOfWork.BranchRepository
                .AnyAsync(other => other.Code == code && other.Id != branch.Id, cancellationToken)
                .ConfigureAwait(false);

            return AppResponses.Conflict<BranchResponse>(codeTaken
                ? $"A branch with code '{code}' already exists."
                : "The branch was changed by someone else. Reload and try again.");
        }

        return AppResponses.Success("Branch updated.", branch.ToResponse());
    }
}
