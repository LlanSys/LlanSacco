using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Domain.Features.Accounting.Contracts;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using Microsoft.Extensions.Logging;

namespace LS.Infrastructure.Messaging.Consumers.Accounting;

/// <summary>Posts journals other contexts ask for. It knows accounts, never the sender's business rules.</summary>
public sealed class JournalPostingRequestedConsumer(
    IAccountingUnitOfWork unitOfWork,
    ILedgerService ledgerService,
    ILogger<JournalPostingRequestedConsumer> logger,
    BackgroundExecutionContext executionContext)
    : LedgerPostingConsumerBase<JournalPostingRequestedIntegrationEvent>(unitOfWork, ledgerService, logger, executionContext)
{
    protected override Guid GetTenantId(JournalPostingRequestedIntegrationEvent evt) => evt.TenantId;
    protected override Guid GetSourceEventId(JournalPostingRequestedIntegrationEvent evt) => evt.SourceId;
    protected override string GetReferenceNumber(JournalPostingRequestedIntegrationEvent evt) => evt.Reference;
    protected override string GetDescription(JournalPostingRequestedIntegrationEvent evt) => evt.Description;

    protected override async Task<IEnumerable<CreateJournalEntryRequest>> BuildEntriesAsync(
        JournalPostingRequestedIntegrationEvent evt,
        CancellationToken cancellationToken)
    {
        var entries = new List<CreateJournalEntryRequest>();

        foreach (var line in evt.Lines)
        {
            entries.Add(new CreateJournalEntryRequest
            {
                AccountId = await ResolveAccountAsync(line, cancellationToken).ConfigureAwait(false),
                Debit = line.Debit,
                Credit = line.Credit,
                Description = line.Description
            });
        }

        return entries;
    }

    private async Task<Guid> ResolveAccountAsync(JournalPostingLine line, CancellationToken cancellationToken)
    {
        var mapping = await _unitOfWork.LedgerAccountMappingRepository
            .FirstOrDefaultAsync(m => m.Subject == line.Subject && m.SubjectId == line.SubjectId, cancellationToken)
            .ConfigureAwait(false);

        var mappedAccountId = line.UsesInterestAccount ? mapping?.InterestGlAccountId : mapping?.ControlGlAccountId;

        var account = mappedAccountId is null
            ? await _unitOfWork.AccountRepository
                .FirstOrDefaultAsync(a => a.AccountCode == line.StandardAccountCode, cancellationToken)
                .ConfigureAwait(false)
            : await _unitOfWork.AccountRepository
                .FirstOrDefaultAsync(a => a.Id == mappedAccountId, cancellationToken)
                .ConfigureAwait(false);

        if (account is null)
        {
            throw new LedgerMappingException(
                $"No ledger account is mapped for {line.Subject}{(line.UsesInterestAccount ? " interest" : string.Empty)}, and the chart of accounts has no account {line.StandardAccountCode}.");
        }

        return account.IsActive
            ? account.Id
            : throw new LedgerMappingException($"Ledger account {account.AccountCode} is inactive.");
    }
}
