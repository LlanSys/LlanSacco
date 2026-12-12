using LS.Application.Features.Accounting.IntegrationEvents;
using LS.Application.Features.Banking.Contracts.Dtos;
using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Application.Features.Banking.Savings;
using LS.Domain.Features.Banking.Contracts;
using LS.SharedKernel.Features.Banking.GuarantorReservations.Dtos;

namespace LS.Application.Features.Banking.Contracts.Implementations;

internal sealed class MemberFundsQueries(IBankingUnitOfWork unitOfWork) : IMemberFundsQueries
{
    public async Task<MemberHoldings> GetHoldingsAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var savingsAccounts = await unitOfWork.SavingsAccountRepository.ListAsync(q => q.Where(x => x.MemberId == memberId), cancellationToken).ConfigureAwait(false);
        var shareAccounts = await unitOfWork.ShareAccountRepository.ListAsync(q => q.Where(x => x.MemberId == memberId), cancellationToken).ConfigureAwait(false);

        decimal totalSavings = 0;

        foreach (var account in savingsAccounts)
        {
            totalSavings += account.Balance;
        }

        decimal totalShares = 0;

        foreach (var account in shareAccounts)
        {
            totalShares += account.TotalValue;
        }

        return new MemberHoldings(totalSavings, totalShares);
    }

    public Task<decimal> GetLoanLimitDepositsAsync(Guid memberId, CancellationToken cancellationToken) =>
        unitOfWork.SavingsAccountRepository.FirstOrDefaultAsync(
            q => q.Where(x => x.MemberId == memberId &&
                x.IsActive && x.Product.IsActive && x.Product.CountsTowardLoanLimit)
                .GroupBy(x => x.MemberId)
                .Select(x => x.Sum(y => y.Balance)),
            cancellationToken);

    public Task<List<GuarantorSavingsAccountResponse>> ListGuarantorReviewAccountsAsync(Guid memberId, CancellationToken cancellationToken) =>
        unitOfWork.SavingsAccountRepository.ListAsync(
            q => q.Where(x => x.MemberId == memberId)
                .OrderBy(x => x.Id)
                .Select(x => new GuarantorSavingsAccountResponse(
                    x.Id,
                    x.Product.Name + " (" + x.Product.Code + ")",
                    x.Balance - x.LockedFunds - x.Product.MinimumBalance,
                    x.LockedFunds,
                    x.IsActive)),
            cancellationToken);

    public async Task<List<JournalPostingLine>> ListGuarantorRecoveryLinesAsync(Guid recoveryId, CancellationToken cancellationToken)
    {
        var taken = await unitOfWork.SavingsTransactionRepository.ListAsync(
            q => q.Where(x => x.GuarantorOperationId == recoveryId).Select(x => new { x.SavingsAccountId, x.Amount }),
            cancellationToken)
            .ConfigureAwait(false);

        var accountIds = taken.Select(x => x.SavingsAccountId).Distinct().ToArray();
        var accounts = await unitOfWork.SavingsAccountRepository.ListAsync(
            q => q.Where(x => accountIds.Contains(x.Id)).Select(x => new { x.Id, x.Product }),
            cancellationToken)
            .ConfigureAwait(false);

        var products = accounts.ToDictionary(x => x.Id, x => x.Product);

        return taken.GroupBy(x => products[x.SavingsAccountId].Id)
            .Select(group => SavingsJournals.MemberSavings(
                products[group.First().SavingsAccountId],
                debit: group.Sum(x => x.Amount),
                credit: 0,
                "Reduce guarantor deposit liability"))
            .ToList();
    }

    public Task<List<GuarantorSavingsAccountResponse>> ListPledgeableAccountsAsync(Guid memberId, CancellationToken cancellationToken) =>
        unitOfWork.SavingsAccountRepository.ListAsync(
            q => q.Where(x => x.MemberId == memberId && x.IsActive &&
                x.Product.IsActive && x.Product.AllowsGuarantorReservations)
                .OrderBy(x => x.Id)
                .Select(x => new GuarantorSavingsAccountResponse(
                    x.Id,
                    x.Product.Name,
                    x.Balance - x.LockedFunds - x.Product.MinimumBalance > 0 ? x.Balance - x.LockedFunds - x.Product.MinimumBalance : 0)),
            cancellationToken);
}
