using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MassTransit;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace LS.Infrastructure.Messaging.Consumers.Accounting;

/// <summary>Posts one journal per message and records rejections in the dead-letter queue.</summary>
public abstract partial class LedgerPostingConsumerBase<TEvent> : IConsumer<TEvent> where TEvent : class, IIntegrationEvent
{
    protected readonly IAccountingUnitOfWork _unitOfWork;
    protected readonly ILedgerService _ledgerService;
    protected readonly ILogger _logger;
    private readonly BackgroundExecutionContext _executionContext;

    protected LedgerPostingConsumerBase(
        IAccountingUnitOfWork unitOfWork,
        ILedgerService ledgerService,
        ILogger logger,
        BackgroundExecutionContext executionContext)
    {
        _unitOfWork = unitOfWork;
        _ledgerService = ledgerService;
        _logger = logger;
        _executionContext = executionContext;
    }

    public async Task Consume(ConsumeContext<TEvent> context)
    {
        var evt = context.Message;
        _executionContext.Initialize(GetTenantId(evt), ICurrentActorProvider.SystemActor);

        try
        {
            var result = await PostAsync(evt, context.CancellationToken).ConfigureAwait(false);

            if (!result.IsSuccess)
            {
                await RecordFailureAsync(context, result.Error?.Message ?? "The journal could not be posted.").ConfigureAwait(false);
                return;
            }

            LogPosted(_logger, typeof(TEvent).Name, context.MessageId);
            await ResolveOpenErrorsAsync(evt, context.CancellationToken).ConfigureAwait(false);
        }
        catch (LedgerMappingException ex)
        {
            await RecordFailureAsync(context, ex.Message).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LogUnexpectedFailure(_logger, typeof(TEvent).Name, context.MessageId, ex);
            throw;
        }
    }

    /// <summary>Posts the journal the event asks for.</summary>
    protected virtual async Task<AppResponse<Guid>> PostAsync(TEvent evt, CancellationToken cancellationToken)
    {
        var entries = await BuildEntriesAsync(evt, cancellationToken).ConfigureAwait(false);
        return await _ledgerService.PostJournalAsync(
            referenceNumber: GetReferenceNumber(evt),
            description: GetDescription(evt),
            transactionDate: evt.OccurredAt,
            entries: entries,
            createdBy: ICurrentActorProvider.SystemActor,
            sourceModule: GetSourceModule(evt),
            cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task RecordFailureAsync(ConsumeContext<TEvent> context, string message)
    {
        var evt = context.Message;
        var eventType = typeof(TEvent).Name;
        var sourceEventId = GetSourceEventId(evt);
        LogRejected(_logger, eventType, context.MessageId, message);

        // A retried or reissued event that fails again updates its open record instead of adding a duplicate.
        var open = await FindOpenErrorAsync(sourceEventId, context.CancellationToken).ConfigureAwait(false);

        if (open is not null)
        {
            open.ErrorMessage = message;
            open.Status = AccountingIntegrationStatuses.Failed;
            open.EventType = eventType;
            open.EventPayload = JsonSerializer.Serialize(evt);
            open.EventId = context.MessageId ?? open.EventId;
            open.OccurredAt = DateTimeOffset.UtcNow;
            open.UpdatedAt = DateTimeOffset.UtcNow;
            open.UpdatedBy = ICurrentActorProvider.SystemActor;
            await _unitOfWork.AccountingIntegrationErrorRepository.UpdateAsync(open, context.CancellationToken).ConfigureAwait(false);
        }
        else
        {
            await _unitOfWork.AccountingIntegrationErrorRepository.CreateAsync(
                new AccountingIntegrationError
                {
                    TenantId = GetTenantId(evt),
                    EventId = context.MessageId ?? Guid.Empty,
                    SourceEventId = sourceEventId,
                    EventType = eventType,
                    EventPayload = JsonSerializer.Serialize(evt),
                    ErrorMessage = message,
                    Status = AccountingIntegrationStatuses.Failed,
                    OccurredAt = DateTimeOffset.UtcNow,
                    CreatedBy = ICurrentActorProvider.SystemActor
                },
                context.CancellationToken)
                .ConfigureAwait(false);
        }

        await _unitOfWork.CompleteAsync(context.CancellationToken).ConfigureAwait(false);
    }

    private async Task ResolveOpenErrorsAsync(TEvent evt, CancellationToken cancellationToken)
    {
        var open = await FindOpenErrorAsync(GetSourceEventId(evt), cancellationToken).ConfigureAwait(false);

        if (open is null)
        {
            return;
        }

        open.Status = AccountingIntegrationStatuses.Resolved;
        open.UpdatedAt = DateTimeOffset.UtcNow;
        open.UpdatedBy = ICurrentActorProvider.SystemActor;
        await _unitOfWork.AccountingIntegrationErrorRepository.UpdateAsync(open, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
    }

    // By source alone: a record saved under an older event type is settled by the journal request that replaced it.
    private Task<AccountingIntegrationError?> FindOpenErrorAsync(Guid sourceEventId, CancellationToken cancellationToken)
        => _unitOfWork.AccountingIntegrationErrorRepository.FirstOrDefaultAsync(
            e => e.SourceEventId == sourceEventId
                && (e.Status == AccountingIntegrationStatuses.Failed
                    || e.Status == AccountingIntegrationStatuses.Retrying
                    || e.Status == AccountingIntegrationStatuses.PendingRetry),
            cancellationToken);

    /// <summary>The business identity of the event, stable across retries and reissues.</summary>
    protected abstract Guid GetSourceEventId(TEvent evt);

    protected abstract string GetReferenceNumber(TEvent evt);
    protected abstract string GetDescription(TEvent evt);
    protected abstract Guid GetTenantId(TEvent evt);

    /// <summary>The module that sent the event; null when the message was saved before modules were recorded.</summary>
    protected abstract string? GetSourceModule(TEvent evt);

    /// <summary>Builds the journal entries. Throws <see cref="LedgerMappingException"/> when they cannot be resolved.</summary>
    protected abstract Task<IEnumerable<CreateJournalEntryRequest>> BuildEntriesAsync(TEvent evt, CancellationToken cancellationToken);

    [LoggerMessage(Level = LogLevel.Information, Message = "Posted ledger event {EventType} {EventId}")]
    private static partial void LogPosted(ILogger logger, string eventType, Guid? eventId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ledger event {EventType} {EventId} rejected: {Reason}")]
    private static partial void LogRejected(ILogger logger, string eventType, Guid? eventId, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unexpected failure posting ledger event {EventType} {EventId}")]
    private static partial void LogUnexpectedFailure(ILogger logger, string eventType, Guid? eventId, Exception exception);

    protected sealed class LedgerMappingException(string message) : Exception(message);
}
