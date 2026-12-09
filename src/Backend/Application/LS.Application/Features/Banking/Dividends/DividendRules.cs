using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Banking.Ledger;
using LS.Application.Features.Banking.Savings;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Dividends;
using LS.Domain.Features.Banking.Settings.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;

namespace LS.Application.Features.Banking.Dividends;

/// <summary>Reads what decides whether a year's dividend is allowed.</summary>
public sealed class DividendRules(
    IBankingUnitOfWork unitOfWork,
    ILedgerSurplus ledgerSurplus,
    ILedgerPosition ledgerPosition,
    IPostedJournals postedJournals,
    ICurrentTenantProvider tenantProvider,
    TimeProvider timeProvider)
{
    private Guid TenantId => tenantProvider.TenantId;

    public async Task<DividendRequirements> GetAsync(
        FinancialYear year,
        BankingSettings settings,
        decimal dividend,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var surplus = await ledgerSurplus.GetAsync(year, cancellationToken).ConfigureAwait(false);
        var transfers = await unitOfWork.ReserveTransferRepository
            .ListAsync(q => q.Where(t => t.TenantId == TenantId && t.Year == year.Year), cancellationToken)
            .ConfigureAwait(false);

        var posted = await postedJournals
            .FindAsync(transfers.Select(t => t.JournalReference).ToArray(), cancellationToken)
            .ConfigureAwait(false);

        var capital = await GetCapitalAsync(settings, dividend, cancellationToken).ConfigureAwait(false);

        return new DividendRequirements(
            year.Year,
            surplus,
            Math.Round(Math.Max(0, surplus.ForYear) * settings.ReserveTransferRate / 100m, 2),
            transfers.Sum(t => t.Amount),
            transfers.Where(t => posted.Contains(t.JournalReference)).Sum(t => t.Amount),
            capital.Check(settings));
    }

    private async Task<CapitalPosition> GetCapitalAsync(BankingSettings settings, decimal dividend, CancellationToken cancellationToken)
    {
        var today = KenyaTime.DateOf(timeProvider.GetUtcNow());
        var ledger = await ledgerPosition
            .GetAsync(FinancialYear.Containing(today, settings.FinancialYearEndMonth), cancellationToken)
            .ConfigureAwait(false);

        var core = ledger.Equity + ledger.EarlierResults + CapitalPosition.CountedResult(ledger.CurrentResult)
            - settings.CapitalDeductions - dividend;

        return new CapitalPosition(
            core,
            await ledgerPosition.GetCreditBalanceAsync(await ShareCapitalAsync(cancellationToken).ConfigureAwait(false), cancellationToken)
                .ConfigureAwait(false),
            ledger.Assets,
            await ledgerPosition.GetCreditBalanceAsync(await DepositsAsync(cancellationToken).ConfigureAwait(false), cancellationToken)
                .ConfigureAwait(false));
    }

    private async Task<List<LedgerSubjectKey>> ShareCapitalAsync(CancellationToken cancellationToken)
    {
        var products = await unitOfWork.ShareProductRepository
            .ListAsync(q => q.Where(p => p.TenantId == TenantId).Select(p => p.Id), cancellationToken)
            .ConfigureAwait(false);

        // The standard account counts even when every product has its own: opening balances are often kept there.
        return
        [
            new(BankingLedgerSubjects.ShareProduct, Guid.Empty, BankingStartingAccounts.ShareCapital),
            .. products.Select(id => new LedgerSubjectKey(BankingLedgerSubjects.ShareProduct, id, BankingStartingAccounts.ShareCapital))
        ];
    }

    private async Task<List<LedgerSubjectKey>> DepositsAsync(CancellationToken cancellationToken)
    {
        var savings = await unitOfWork.SavingsProductRepository
            .ListAsync(q => q.Where(p => p.TenantId == TenantId), cancellationToken)
            .ConfigureAwait(false);

        var fixedDeposits = await unitOfWork.DepositProductRepository
            .ListAsync(q => q.Where(p => p.TenantId == TenantId).Select(p => p.Id), cancellationToken)
            .ConfigureAwait(false);

        return
        [
            new(BankingLedgerSubjects.SavingsProduct, Guid.Empty, BankingStartingAccounts.NonWithdrawableDeposits),
            new(BankingLedgerSubjects.DepositProduct, Guid.Empty, BankingStartingAccounts.FixedDeposits),
            new(BankingLedgerSubjects.CurrentAccounts, Guid.Empty, BankingStartingAccounts.MemberSavings),
            .. savings.Select(p => new LedgerSubjectKey(BankingLedgerSubjects.SavingsProduct, p.Id, SavingsJournals.MemberAccountCode(p))),
            .. fixedDeposits.Select(id => new LedgerSubjectKey(BankingLedgerSubjects.DepositProduct, id, BankingStartingAccounts.FixedDeposits))
        ];
    }
}
