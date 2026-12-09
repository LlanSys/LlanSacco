using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.ValueObjects;

namespace LS.Application.Features.Accounting.Services;

public sealed class LedgerPositionReader(IAccountingUnitOfWork unitOfWork, TimeProvider clock) : ILedgerPosition
{
    public async Task<LedgerPosition> GetAsync(FinancialYear currentYear, CancellationToken cancellationToken)
    {
        var accounts = await unitOfWork.AccountRepository.ListAsync(q => q, cancellationToken).ConfigureAwait(false);
        var now = await unitOfWork.AccountRepository.GetAccountBalancesAsync(clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        var before = await unitOfWork.AccountRepository
            .GetAccountBalancesAsync(KenyaTime.EndOf(currentYear.Start.AddDays(-1)), cancellationToken)
            .ConfigureAwait(false);

        // Balances are debits less credits.
        var earlier = -Sum(before, AccountType.Revenue, AccountType.Expense);

        return new LedgerPosition(
            Sum(now, AccountType.Asset),
            -Sum(now, AccountType.Equity),
            earlier,
            -Sum(now, AccountType.Revenue, AccountType.Expense) - earlier);

        decimal Sum(Dictionary<Guid, decimal> balances, params AccountType[] types) =>
            accounts.Where(account => types.Contains(account.AccountType)).Sum(account => balances.GetValueOrDefault(account.Id));
    }

    public async Task<decimal> GetCreditBalanceAsync(IReadOnlyCollection<LedgerSubjectKey> subjects, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(subjects);
        var byCode = (await unitOfWork.AccountRepository.ListAsync(q => q, cancellationToken).ConfigureAwait(false))
            .ToDictionary(account => account.AccountCode, account => account.Id, StringComparer.Ordinal);

        var mapped = (await unitOfWork.LedgerAccountMappingRepository.ListAsync(q => q, cancellationToken).ConfigureAwait(false))
            .ToDictionary(mapping => (mapping.Subject, mapping.SubjectId), mapping => mapping.ControlGlAccountId);

        var balances = await unitOfWork.AccountRepository.GetAccountBalancesAsync(clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);

        return -subjects
            .Select(subject => mapped.TryGetValue((subject.Subject, subject.SubjectId), out var id)
                ? id
                : byCode.GetValueOrDefault(subject.StandardAccountCode))
            .Distinct()
            .Sum(id => balances.GetValueOrDefault(id));
    }
}
