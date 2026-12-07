using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Loans.IntegrationEvents;
using LS.Application.Features.Membership.IntegrationEvents;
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
    ILogger<RetryIntegrationEventCommandHandler> logger)
    : IRequestHandler<RetryIntegrationEventCommand, AppResponse<bool>>
{
    private static readonly TimeSpan RetryInFlightWindow = TimeSpan.FromMinutes(2);

    // Ledger events the Accounting consumers handle, by the name recorded in the dead-letter queue.
    private static readonly IReadOnlyDictionary<string, Type> LedgerEventTypes = new[]
    {
        typeof(LoanDisbursedIntegrationEvent),
        typeof(LoanRepaymentIntegrationEvent),
        typeof(GuarantorRecoveryCompletedIntegrationEvent),
        typeof(MemberTransactionPostedIntegrationEvent),
        typeof(JournalPostingRequestedIntegrationEvent)
    }
        .ToDictionary(t => t.Name, StringComparer.Ordinal);

    // Loan events saved before they carried the product identity must be rebuilt by Loans.
    private static readonly HashSet<string> ReissuedWithoutProduct = new(StringComparer.Ordinal)
    {
        nameof(LoanDisbursedIntegrationEvent),
        nameof(LoanRepaymentIntegrationEvent)
    };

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

        if (!LedgerEventTypes.TryGetValue(error.EventType, out var type))
        {
            return AppResponses.Failure<bool>("The integration event type is unsupported.");
        }

        IIntegrationEvent? message;

        try
        {
            message = JsonSerializer.Deserialize(error.EventPayload, type) as IIntegrationEvent;
        }
        catch (JsonException)
        {
            message = null;
        }

        if (message is null)
        {
            return AppResponses.Failure<bool>("The saved integration event could not be read.");
        }

        var sourceEventId = SourceEventIdOf(message);
        error.SourceEventId ??= sourceEventId;
        var reissue = ReissuedWithoutProduct.Contains(error.EventType) && !HasLoanProduct(message);

        // The status change and the outgoing message commit together, so a retry is never lost or sent twice.
        error.Status = AccountingIntegrationStatuses.Retrying;
        error.UpdatedAt = DateTimeOffset.UtcNow;
        error.UpdatedBy = actorProvider.ActorId;
        await unitOfWork.AccountingIntegrationErrorRepository.UpdateAsync(error, cancellationToken).ConfigureAwait(false);

        if (reissue)
        {
            await publisher.PublishAsync(
                new LedgerEventReissueRequestedIntegrationEvent(error.TenantId, error.EventType, sourceEventId, actorProvider.ActorId),
                cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            await publisher.PublishAsync((dynamic)message, cancellationToken);
        }

        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        LogRetried(logger, error.Id, reissue);
        return AppResponses.Success(
            reissue
                ? "Reissue requested from the source records. Refresh to see the posting outcome."
                : "Retry sent. Refresh to see the posting outcome.",
            true);
    }

    private static Guid SourceEventIdOf(IIntegrationEvent message) => message switch
    {
        LoanDisbursedIntegrationEvent e => e.EventId,
        LoanRepaymentIntegrationEvent e => e.EventId,
        GuarantorRecoveryCompletedIntegrationEvent e => e.EventId,
        MemberTransactionPostedIntegrationEvent e => e.MemberTransactionId,
        JournalPostingRequestedIntegrationEvent e => e.SourceId,
        _ => Guid.Empty
    };

    private static bool HasLoanProduct(IIntegrationEvent message) => message switch
    {
        LoanDisbursedIntegrationEvent e => e.LoanProductId is { } id && id != Guid.Empty,
        LoanRepaymentIntegrationEvent e => e.LoanProductId is { } id && id != Guid.Empty,
        _ => true
    };

    [LoggerMessage(Level = LogLevel.Information, Message = "Retried integration error {ErrorId} (reissue requested: {Reissue})")]
    private static partial void LogRetried(ILogger logger, Guid errorId, bool reissue);

}
