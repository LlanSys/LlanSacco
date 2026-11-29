using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Loans.IntegrationEvents;
using LS.Application.Features.Loans.LoanApplications.Commands;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Contracts.Implementations.Common;
using MassTransit;
using MediatR;
using Microsoft.Extensions.Logging;

namespace LS.Infrastructure.Messaging.Consumers.Loans;

/// <summary>Loans answers Accounting's reissue requests for the ledger events Loans owns.</summary>
public sealed partial class LedgerEventReissueRequestedConsumer(
    ISender sender,
    BackgroundExecutionContext executionContext,
    ILogger<LedgerEventReissueRequestedConsumer> logger)
    : IConsumer<LedgerEventReissueRequestedIntegrationEvent>
{
    private static readonly HashSet<string> LoanEventTypes = new(StringComparer.Ordinal)
    {
        nameof(LoanDisbursedIntegrationEvent),
        nameof(LoanRepaymentIntegrationEvent)
    };

    public async Task Consume(ConsumeContext<LedgerEventReissueRequestedIntegrationEvent> context)
    {
        var request = context.Message;
        if (!LoanEventTypes.Contains(request.EventType))
        {
            return; // Another context owns this event type.
        }

        executionContext.Initialize(request.TenantId, string.IsNullOrWhiteSpace(request.RequestedBy) ? ICurrentActorProvider.SystemActor : request.RequestedBy);
        var result = await sender.Send(new ReissueLoanLedgerEventCommand(request.EventType, request.SourceEventId), context.CancellationToken)
            .ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            // Not redelivered: the dead-letter record stays Retrying until an operator retries it again (allowed once stale).
            LogRejected(logger, request.EventType, request.SourceEventId, result.Error?.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ledger reissue for {EventType} {SourceEventId} rejected: {Reason}")]
    private static partial void LogRejected(ILogger logger, string eventType, Guid sourceEventId, string? reason);
}
