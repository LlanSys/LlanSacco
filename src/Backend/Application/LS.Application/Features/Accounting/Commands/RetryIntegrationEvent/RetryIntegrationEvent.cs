using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace LS.Application.Features.Accounting.Commands;

public record RetryIntegrationEventCommand(Guid ErrorId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

/// <summary>
/// Sends a failed ledger event again. The record moves to Retrying in the same commit that places the message in the
/// Accounting outbox; the consumer's outcome then resolves it or returns it to Failed with the new reason. Posting is
/// idempotent by journal reference, so a retry never posts twice.
/// </summary>
internal partial class RetryIntegrationEventCommandHandler(
    IAccountingUnitOfWork unitOfWork,
    IContextEventPublisher<IAccountingUnitOfWork> publisher,
    ICurrentActorProvider actorProvider,
    IEnumerable<ILedgerEventReissuer> reissuers,
    ILogger<RetryIntegrationEventCommandHandler> logger)
    : IRequestHandler<RetryIntegrationEventCommand, AppResponse<bool>>
{
    private static readonly TimeSpan RetryInFlightWindow = TimeSpan.FromMinutes(2);

    public async Task<AppResponse<bool>> Handle(RetryIntegrationEventCommand request, CancellationToken cancellationToken)
    {
        var error = await unitOfWork.AccountingIntegrationErrorRepository.FindByIdAsync(request.ErrorId, cancellationToken).ConfigureAwait(false);

        if (error is null)
        {
            return AppResponses.NotFound<bool>("Integration error not found.");
        }

        // A Retrying record whose outcome never arrived (for example a rejected reissue) may be retried once stale.
        var staleRetry = error.Status == AccountingIntegrationStatuses.Retrying
            && (error.UpdatedAt ?? error.CreatedAt) < DateTimeOffset.UtcNow - RetryInFlightWindow;

        if (!AccountingIntegrationStatuses.CanRetry(error.Status) && !staleRetry)
        {
            return AppResponses.Conflict<bool>($"The integration event is {error.Status} and cannot be retried now.");
        }

        JournalPostingRequestedIntegrationEvent? journal = null;

        if (error.EventType == nameof(JournalPostingRequestedIntegrationEvent))
        {
            try
            {
                journal = JsonSerializer.Deserialize<JournalPostingRequestedIntegrationEvent>(error.EventPayload);
            }
            catch (JsonException)
            {
                // Reported below.
            }

            if (journal is null)
            {
                return AppResponses.Failure<bool>("The saved integration event could not be read.");
            }

            error.SourceEventId ??= journal.SourceId;
        }
        else if (error.SourceEventId is null || !reissuers.Any(reissuer => reissuer.CanReissue(error.EventType)))
        {
            return AppResponses.Failure<bool>("The integration event type is unsupported.");
        }

        // The status change and the outgoing message commit together, so a retry is never lost or sent twice.
        error.Status = AccountingIntegrationStatuses.Retrying;
        error.UpdatedAt = DateTimeOffset.UtcNow;
        error.UpdatedBy = actorProvider.ActorId;
        await unitOfWork.AccountingIntegrationErrorRepository.UpdateAsync(error, cancellationToken).ConfigureAwait(false);

        if (journal is not null)
        {
            await publisher.PublishAsync(journal, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await publisher.PublishAsync(
                new LedgerEventReissueRequestedIntegrationEvent(error.TenantId, error.EventType, error.SourceEventId!.Value, actorProvider.ActorId),
                cancellationToken)
                .ConfigureAwait(false);
        }

        var reissue = journal is null;
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        LogRetried(logger, error.Id, reissue);
        return AppResponses.Success(
            reissue
                ? "Reissue requested from the source records. Refresh to see the posting outcome."
                : "Retry sent. Refresh to see the posting outcome.",
            true);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Retried integration error {ErrorId} (reissue requested: {Reissue})")]
    private static partial void LogRetried(ILogger logger, Guid errorId, bool reissue);

}
