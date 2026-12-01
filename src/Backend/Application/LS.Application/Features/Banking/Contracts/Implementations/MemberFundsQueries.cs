using LS.Application.Features.Banking.Contracts.Dtos;
using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.SharedKernel.Features.Loans.Dtos;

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
