using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Banking.Savings;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Dividends.Enums;
using LS.Domain.Features.Banking.Savings;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;

namespace LS.Application.Features.Banking.Ledger;

/// <summary>What members hold, the interest and dividends owed to them, and the cash in tills and vaults. Closed accounts count too.</summary>
public sealed class BankingSubledgerBalances(IBankingUnitOfWork unitOfWork, ICurrentTenantProvider tenantProvider) : ISubledgerBalances
{
    private Guid TenantId => tenantProvider.TenantId;

    public async Task<IReadOnlyList<SubledgerBalance>> GetAsync(CancellationToken cancellationToken) =>
    [
        .. await SavingsAsync(cancellationToken).ConfigureAwait(false),
        .. await SharesAsync(cancellationToken).ConfigureAwait(false),
        .. await FixedDepositsAsync(cancellationToken).ConfigureAwait(false),
        .. await FosaAsync(cancellationToken).ConfigureAwait(false),
        .. await InterestOwedAsync(cancellationToken).ConfigureAwait(false),
        .. await DividendsOwedAsync(cancellationToken).ConfigureAwait(false),
        .. await CashAsync(cancellationToken).ConfigureAwait(false)
    ];

    private async Task<IEnumerable<SubledgerBalance>> SavingsAsync(CancellationToken cancellationToken)
    {
        var products = await unitOfWork.SavingsProductRepository
            .ListAsync(q => q.Where(p => p.TenantId == TenantId), cancellationToken)
            .ConfigureAwait(false);

        var held = (await unitOfWork.SavingsAccountRepository.ListAsync(
            q => q.Where(a => a.TenantId == TenantId)
                .GroupBy(a => a.SavingsProductId)
                .Select(g => new { Id = g.Key, Total = g.Sum(a => a.Balance) }),
            cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(t => t.Id, t => t.Total);

        return products.Select(p => new SubledgerBalance(
            BankingLedgerSubjects.SavingsProduct,
            p.Id,
            SavingsJournals.MemberAccountCode(p),
            p.Name,
            held.GetValueOrDefault(p.Id)));
    }

    private async Task<IEnumerable<SubledgerBalance>> SharesAsync(CancellationToken cancellationToken)
    {
        var products = await unitOfWork.ShareProductRepository
            .ListAsync(q => q.Where(p => p.TenantId == TenantId), cancellationToken)
            .ConfigureAwait(false);

        var held = (await unitOfWork.ShareAccountRepository.ListAsync(
            q => q.Where(a => a.TenantId == TenantId)
                .GroupBy(a => a.ShareProductId)
                .Select(g => new { Id = g.Key, Total = g.Sum(a => a.TotalValue) }),
            cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(t => t.Id, t => t.Total);

        return products.Select(p => new SubledgerBalance(
            BankingLedgerSubjects.ShareProduct,
            p.Id,
            BankingStartingAccounts.ShareCapital,
            p.Name,
            held.GetValueOrDefault(p.Id)));
    }

    private async Task<IEnumerable<SubledgerBalance>> FixedDepositsAsync(CancellationToken cancellationToken)
    {
        var products = await unitOfWork.DepositProductRepository
            .ListAsync(q => q.Where(p => p.TenantId == TenantId), cancellationToken)
            .ConfigureAwait(false);

        var held = (await unitOfWork.DepositAccountRepository.ListAsync(
            q => q.Where(a => a.TenantId == TenantId)
                .GroupBy(a => a.DepositProductId)
                .Select(g => new { Id = g.Key, Total = g.Sum(a => a.Balance) }),
            cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(t => t.Id, t => t.Total);

        return products.Select(p => new SubledgerBalance(
            BankingLedgerSubjects.DepositProduct,
            p.Id,
            BankingStartingAccounts.FixedDeposits,
            p.Name,
            held.GetValueOrDefault(p.Id)));
    }

    private async Task<IEnumerable<SubledgerBalance>> FosaAsync(CancellationToken cancellationToken)
    {
        var held = await unitOfWork.FosaAccountRepository
            .ListAsync(q => q.Where(a => a.TenantId == TenantId).Select(a => a.Balance), cancellationToken)
            .ConfigureAwait(false);

        return
        [
            new SubledgerBalance(
                BankingLedgerSubjects.CurrentAccounts,
                Guid.Empty,
                BankingStartingAccounts.MemberSavings,
                "FOSA accounts",
                held.Sum())
        ];
    }

    /// <summary>
    /// Daily estimates for years not yet approved, approved savings interest not yet paid, and fixed deposit interest posted but
    /// not yet paid.
    /// </summary>
    private async Task<IEnumerable<SubledgerBalance>> InterestOwedAsync(CancellationToken cancellationToken)
    {
        var settings = await unitOfWork.BankingSettingsRepository.GetOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var approved = await unitOfWork.SavingsInterestRunRepository.ListAsync(
            q => q.Where(r => r.TenantId == TenantId
                && (r.Status == SavingsInterestRunStatus.Approved || r.Status == SavingsInterestRunStatus.Paid))
                .Select(r => new { r.Id, r.SavingsProductId, r.Year }),
            cancellationToken)
            .ConfigureAwait(false);

        var settled = approved.Select(r => (r.SavingsProductId, r.Year)).ToHashSet();
        var estimates = await unitOfWork.SavingsInterestAccrualRepository.ListAsync(
            q => q.Where(a => a.TenantId == TenantId).Select(a => new { a.SavingsProductId, a.AccruedOn, a.Amount }),
            cancellationToken)
            .ConfigureAwait(false);

        var estimated = estimates
            .Where(a => !settled.Contains((a.SavingsProductId, FinancialYear.Containing(a.AccruedOn, settings.FinancialYearEndMonth).Year)))
            .Sum(a => a.Amount);

        var runIds = approved.Select(r => r.Id).ToArray();
        var unpaid = await unitOfWork.SavingsInterestAllocationRepository.ListAsync(
            q => q.Where(a => a.TenantId == TenantId && a.PaidAt == null && runIds.Contains(a.SavingsInterestRunId)).Select(a => a.Interest),
            cancellationToken)
            .ConfigureAwait(false);

        var fixedDeposits = await unitOfWork.DepositAccountRepository
            .ListAsync(q => q.Where(a => a.TenantId == TenantId).Select(a => a.InterestInLedger), cancellationToken)
            .ConfigureAwait(false);

        return [Owed("Savings interest", estimated + unpaid.Sum()), Owed("Fixed deposit interest", fixedDeposits.Sum())];

        static SubledgerBalance Owed(string name, decimal amount) =>
            new(BankingLedgerSubjects.InterestPayable, Guid.Empty, BankingStartingAccounts.InterestPayable, name, amount);
    }

    private async Task<IEnumerable<SubledgerBalance>> DividendsOwedAsync(CancellationToken cancellationToken)
    {
        var approved = await unitOfWork.DividendRunRepository.ListAsync(
            q => q.Where(r => r.TenantId == TenantId && r.Status == DividendRunStatus.Approved).Select(r => r.Id),
            cancellationToken)
            .ConfigureAwait(false);

        var unpaid = await unitOfWork.DividendAllocationRepository.ListAsync(
            q => q.Where(a => a.TenantId == TenantId && a.PaidAt == null && approved.Contains(a.DividendRunId)).Select(a => a.Dividend),
            cancellationToken)
            .ConfigureAwait(false);

        return
        [
            new SubledgerBalance(
                BankingLedgerSubjects.DividendsPayable,
                Guid.Empty,
                BankingStartingAccounts.DividendsPayable,
                "Dividends",
                unpaid.Sum())
        ];
    }

    // A SACCO that has set up no tills or vaults keeps its cash outside the app, so there is nothing to compare.
    private async Task<IEnumerable<SubledgerBalance>> CashAsync(CancellationToken cancellationToken)
    {
        var tills = await unitOfWork.TellerTillRepository
            .ListAsync(q => q.Where(t => t.TenantId == TenantId).Select(t => t.CurrentBalance), cancellationToken)
            .ConfigureAwait(false);

        var vaults = await unitOfWork.VaultRepository
            .ListAsync(q => q.Where(v => v.TenantId == TenantId).Select(v => v.CurrentBalance), cancellationToken)
            .ConfigureAwait(false);

        return tills.Count + vaults.Count == 0 ? [] : [Cash("Tills", tills.Sum()), Cash("Vaults", vaults.Sum())];

        static SubledgerBalance Cash(string name, decimal amount) =>
            new(LedgerAccountSubjects.CashInHand, Guid.Empty, StandardChartOfAccounts.CashInHand, name, amount);
    }
}
