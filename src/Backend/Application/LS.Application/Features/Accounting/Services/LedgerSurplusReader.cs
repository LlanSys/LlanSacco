using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.ValueObjects;

namespace LS.Application.Features.Accounting.Services;

/// <summary>
/// No closing entry moves a year's result into retained earnings, so the undistributed surplus is that account together with
/// all income and expenses to the end of the year.
/// </summary>
public sealed class LedgerSurplusReader(IAccountingUnitOfWork unitOfWork, TimeProvider clock) : ILedgerSurplus
{
    public async Task<LedgerSurplus> GetAsync(FinancialYear year, CancellationToken cancellationToken)
    {
        var accounts = await unitOfWork.AccountRepository.ListAsync(q => q, cancellationToken).ConfigureAwait(false);
        var results = accounts.Where(a => a.AccountType is AccountType.Revenue or AccountType.Expense).Select(a => a.Id).ToList();
        var mapping = await unitOfWork.LedgerAccountMappingRepository
            .FirstOrDefaultAsync(m => m.Subject == LedgerAccountSubjects.RetainedEarnings && m.SubjectId == Guid.Empty, cancellationToken)
            .ConfigureAwait(false);

        var retainedId = mapping?.ControlGlAccountId
            ?? accounts.FirstOrDefault(a => a.AccountCode == StandardChartOfAccounts.RetainedEarnings)?.Id
            ?? Guid.Empty;

        var end = KenyaTime.EndOf(year.End);
        var inYear = await unitOfWork.AccountRepository
            .GetAccountBalancesAsync(KenyaTime.StartOf(year.Start), end, cancellationToken)
            .ConfigureAwait(false);

        var toYearEnd = await unitOfWork.AccountRepository.GetAccountBalancesAsync(end, cancellationToken).ConfigureAwait(false);

        // Read as of now: dividends and transfers to reserves are recorded after the year they come from.
        var current = await unitOfWork.AccountRepository.GetAccountBalancesAsync(clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);

        // Balances are debits less credits, so a surplus is negative.
        return new LedgerSurplus(
            -results.Sum(id => inYear.GetValueOrDefault(id)),
            -results.Sum(id => toYearEnd.GetValueOrDefault(id)) - current.GetValueOrDefault(retainedId));
    }
}
