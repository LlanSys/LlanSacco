using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Dividends.Enums;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Banking.Dividends.Commands;

/// <summary>Drops a dividend that has not been approved, so it can be prepared again.</summary>
public sealed record CancelDividendCommand(Guid RunId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class CancelDividendCommandHandler(IBankingUnitOfWork unitOfWork)
    : IRequestHandler<CancelDividendCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(CancelDividendCommand command, CancellationToken cancellationToken)
    {
        var run = await unitOfWork.DividendRunRepository.FindByIdAsync(command.RunId, cancellationToken).ConfigureAwait(false);

        if (run is null)
        {
            return AppResponses.NotFound<bool>("Dividend not found.");
        }

        if (run.Status != DividendRunStatus.Prepared)
        {
            return AppResponses.Conflict<bool>("Only a dividend waiting for approval can be cancelled.");
        }

        run.Status = DividendRunStatus.Cancelled;
        await unitOfWork.DividendRunRepository.UpdateAsync(run, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Dividend cancelled.", true);
    }
}
