using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Accounting.Commands;

/// <summary>Ends a personal ceiling. Approvals already given under it stand, and the grant stays in the history.</summary>
public sealed record RevokeApproverCeilingCommand(Guid CeilingId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class RevokeApproverCeilingCommandHandler(
    IAccountingUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts,
    TimeProvider clock) : IRequestHandler<RevokeApproverCeilingCommand, AppResponse<bool>>
{
    private const string AlreadyRevoked = "The ceiling has already been revoked.";

    public async Task<AppResponse<bool>> Handle(RevokeApproverCeilingCommand command, CancellationToken cancellationToken)
    {
        var ceiling = await unitOfWork.ApproverCeilingRepository.FindByIdAsync(command.CeilingId, cancellationToken).ConfigureAwait(false);

        if (ceiling is null)
        {
            return AppResponses.NotFound<bool>("Ceiling not found.");
        }

        if (ceiling.RevokedAt is not null)
        {
            return AppResponses.Conflict<bool>(AlreadyRevoked);
        }

        ceiling.RevokedAt = clock.GetUtcNow();
        ceiling.RevokedBy = actorProvider.ActorId;

        try
        {
            await unitOfWork.ApproverCeilingRepository.UpdateAsync(ceiling, cancellationToken).ConfigureAwait(false);
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<bool>(AlreadyRevoked);
        }

        return AppResponses.Success("Ceiling revoked.", true);
    }
}
