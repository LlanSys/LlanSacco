using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.SharedKernel.Dtos.Common;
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
    protected override string? GetSourceModule(JournalPostingRequestedIntegrationEvent evt) => evt.SourceModule;

    protected override Task<AppResponse<Guid>> PostAsync(JournalPostingRequestedIntegrationEvent evt, CancellationToken cancellationToken) =>
        evt.ReversesReference is not { } original
            ? base.PostAsync(evt, cancellationToken)
            : _ledgerService.PostReversalAsync(
                original,
                evt.Reference,
                evt.Description,
                evt.OccurredAt,
                ICurrentActorProvider.SystemActor,
                evt.SourceModule ?? throw new LedgerMappingException("A reversal must name the module that posted the original."),
                cancellationToken);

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
                Description = line.Description,
                BranchId = line.BranchId,
                CostCenterId = line.CostCenterId
            });
        }

        return entries;
    }

    private async Task<Guid> ResolveAccountAsync(JournalPostingLine line, CancellationToken cancellationToken)
    {
        var accountId = line.AccountId;

        if (accountId is null)
        {
            var mapping = await _unitOfWork.LedgerAccountMappingRepository
                .FirstOrDefaultAsync(m => m.Subject == line.Subject && m.SubjectId == line.SubjectId, cancellationToken)
                .ConfigureAwait(false);

            accountId = line.UsesInterestAccount ? mapping?.InterestGlAccountId : mapping?.ControlGlAccountId;
        }

        var account = accountId is null
            ? await FindStandardAccountAsync(line.StandardAccountCode, cancellationToken).ConfigureAwait(false)
            : await _unitOfWork.AccountRepository
                .FirstOrDefaultAsync(a => a.Id == accountId, cancellationToken)
                .ConfigureAwait(false);

        if (account is null)
        {
            var missing = line.AccountId is not null
                ? "The chosen ledger account was not found"
                : $"No ledger account is mapped for {line.Subject}{(line.UsesInterestAccount ? " interest" : string.Empty)}";

            throw new LedgerMappingException(
                accountId is null && line.StandardAccountCode is { } code
                    ? $"{missing}, and the chart of accounts has no account {code}."
                    : $"{missing}.");
        }

        return account.IsActive
            ? account.Id
            : throw new LedgerMappingException($"Ledger account {account.AccountCode} is inactive.");
    }

    private async Task<Account?> FindStandardAccountAsync(string? code, CancellationToken cancellationToken) =>
        code is null
            ? null
            : await _unitOfWork.AccountRepository
                .FirstOrDefaultAsync(a => a.AccountCode == code, cancellationToken)
                .ConfigureAwait(false);
}
