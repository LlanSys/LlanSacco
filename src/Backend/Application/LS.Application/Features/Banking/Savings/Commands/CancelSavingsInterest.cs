using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Banking.Savings.Commands;

/// <summary>Drops interest that has not been approved, so it can be prepared again.</summary>
public sealed record CancelSavingsInterestCommand(Guid RunId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class CancelSavingsInterestCommandHandler(IBankingUnitOfWork unitOfWork)
    : IRequestHandler<CancelSavingsInterestCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(CancelSavingsInterestCommand command, CancellationToken cancellationToken)
    {
        var run = await unitOfWork.SavingsInterestRunRepository.FindByIdAsync(command.RunId, cancellationToken).ConfigureAwait(false);

        if (run is null)
        {
            return AppResponses.NotFound<bool>("Interest not found.");
        }

        if (run.Status != SavingsInterestRunStatus.Prepared)
        {
            return AppResponses.Conflict<bool>("Only interest waiting for approval can be cancelled.");
        }

        run.Status = SavingsInterestRunStatus.Cancelled;
        await unitOfWork.SavingsInterestRunRepository.UpdateAsync(run, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Interest cancelled.", true);
    }
}
