using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using Microsoft.Extensions.Logging;

namespace LS.Infrastructure.Messaging.Consumers.Accounting;

/// <summary>Posts another context's event through the tenant's <see cref="TransactionTypeGlMapping"/>.</summary>
public abstract class AccountingEventHandlerBase<TEvent>(
    IAccountingUnitOfWork unitOfWork,
    ILedgerService ledgerService,
    ILogger logger,
    BackgroundExecutionContext executionContext)
    : LedgerPostingConsumerBase<TEvent>(unitOfWork, ledgerService, logger, executionContext) where TEvent : class, IIntegrationEvent
{
    protected sealed override async Task<IEnumerable<CreateJournalEntryRequest>> BuildEntriesAsync(TEvent evt, CancellationToken cancellationToken)
    {
        var transactionTypeCode = GetTransactionTypeCode(evt);
        var mapping = await _unitOfWork.TransactionTypeGlMappingRepository
            .FirstOrDefaultAsync(m => m.TransactionTypeCode == transactionTypeCode, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new LedgerMappingException("No ledger mapping is configured for the transaction type.");

        var rejection = await ValidateMappingAsync(evt, mapping, cancellationToken).ConfigureAwait(false);

        if (rejection is not null)
        {
            throw new LedgerMappingException(rejection);
        }

        return await CreateJournalEntriesAsync(evt, mapping).ConfigureAwait(false);
    }

    protected abstract string GetTransactionTypeCode(TEvent evt);

    protected virtual Task<string?> ValidateMappingAsync(TEvent evt, TransactionTypeGlMapping mapping, CancellationToken cancellationToken)
        => Task.FromResult<string?>(null);

    protected abstract Task<IEnumerable<CreateJournalEntryRequest>> CreateJournalEntriesAsync(TEvent evt, TransactionTypeGlMapping mapping);

    protected Guid ResolveAccountId(string source, Guid? explicitId, Guid? channelId, Guid? productId)
        => source switch
        {
            "EXPLICIT_GL" => explicitId ?? throw new LedgerMappingException("The explicit ledger account is missing."),
            "CHANNEL_ACCOUNT" => channelId ?? throw new LedgerMappingException("The payment channel ledger account is missing."),
            "PRODUCT_ACCOUNT" => productId ?? throw new LedgerMappingException("The product ledger account is missing."),
            _ => throw new LedgerMappingException("The ledger account source is unsupported.")
        };

    /// <summary>
    /// Resolves the Accounting-owned ledger accounts for a product. Throws a mapping failure, recorded in the DLQ,
    /// when the event carries no product or the product has no mapping.
    /// </summary>
    protected async Task<LedgerAccountMapping> ResolveProductAccountsAsync(string subject, Guid? productId)
    {
        if (!productId.HasValue || productId.Value == Guid.Empty)
        {
            throw new LedgerMappingException("The event does not identify its product.");
        }

        return await _unitOfWork.LedgerAccountMappingRepository
            .FirstOrDefaultAsync(m => m.Subject == subject && m.SubjectId == productId.Value, ConsumeCancellation)
            .ConfigureAwait(false)
            ?? throw new LedgerMappingException("The product ledger account is not mapped.");
    }

    /// <summary>The payment channel named on the event, or the tenant's default payment channel.</summary>
    protected async Task<Guid?> ResolvePaymentChannelAsync(Guid? eventChannelGlAccountId)
    {
        if (eventChannelGlAccountId.HasValue)
        {
            return eventChannelGlAccountId;
        }

        var fallback = await _unitOfWork.LedgerAccountMappingRepository
            .FirstOrDefaultAsync(m => m.Subject == LedgerAccountSubjects.DefaultPaymentChannel && m.SubjectId == Guid.Empty, ConsumeCancellation)
            .ConfigureAwait(false);

        return fallback?.ControlGlAccountId;
    }

    protected static Guid RequireAccount(Guid? accountId, string missingMessage)
        => accountId ?? throw new LedgerMappingException(missingMessage);
}
