using LS.Application.Features.Loans.Contracts.Interfaces;
using LS.Application.Features.Loans.LoanAccounts;
using LS.Domain.Features.Loans;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Shared.ValueObjects;
using LS.Domain.Features.Loans.Enums;

namespace LS.Application.Features.Loans.Contracts.Implementations;

internal sealed class LoanOwnershipQueries(ILoansUnitOfWork unitOfWork, TimeProvider? clock = null) : ILoanOwnershipQueries
{
    public async Task<bool> AllBelongToMemberAsync(Guid tenantId, Guid memberId, IReadOnlyCollection<Guid> loanIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(loanIds);
        var ids = loanIds.Distinct().ToArray();

        var matchedLoans = await unitOfWork.LoanApplicationRepository.CountAsync(
            loan => ids.Contains(loan.Id) && loan.TenantId == tenantId && loan.MemberId == memberId, cancellationToken)
            .ConfigureAwait(false);

        return matchedLoans == ids.Length;
    }

    public async Task<IReadOnlyDictionary<string, RepayableLoan>> FindByNumbersAsync(
        Guid tenantId, IReadOnlyCollection<string> loanNumbers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(loanNumbers);
        var found = new Dictionary<string, RepayableLoan>(StringComparer.Ordinal);
        var today = KenyaTime.DateOf((clock ?? TimeProvider.System).GetUtcNow());

        foreach (var numbers in loanNumbers.Distinct(StringComparer.Ordinal).Chunk(500))
        {
            var loans = await unitOfWork.LoanApplicationRepository
                .ListAsync(q => q.Where(loan => loan.TenantId == tenantId && numbers.Contains(loan.ApplicationNumber)), cancellationToken)
                .ConfigureAwait(false);

            LoanApplication[] open = [.. loans.Where(loan => LoanStatuses.CanBeRepaid(loan.Status))];
            var accounts = await LoanAccountReader.ReadAsync(unitOfWork, open, cancellationToken).ConfigureAwait(false);

            foreach (var loan in loans)
            {
                var account = accounts.GetValueOrDefault(loan.Id);
                account?.ChargeThrough(today);
                found[loan.ApplicationNumber] = new RepayableLoan(
                    loan.Id, loan.ApplicationNumber, loan.MemberId, account?.SettlementAmount(today) ?? 0, account is not null);
            }
        }

        return found;
    }

    public Task<bool> HasOpenLoanAsync(Guid tenantId, Guid memberId, CancellationToken cancellationToken) =>
        unitOfWork.LoanApplicationRepository.AnyAsync(
            loan => loan.TenantId == tenantId && loan.MemberId == memberId
                && (loan.Status == LoanStatus.Approved || loan.Status == LoanStatus.DisbursementPending
                    || loan.Status == LoanStatus.Disbursed || loan.Status == LoanStatus.Active
                    || loan.Status == LoanStatus.Arrears || loan.Status == LoanStatus.Defaulted),
            cancellationToken);
}
