using LS.Application.Features.Loans.Contracts.Interfaces;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Enums;

namespace LS.Application.Features.Loans.Contracts.Implementations;

internal sealed class LoanOwnershipQueries(ILoansUnitOfWork unitOfWork) : ILoanOwnershipQueries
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

    public Task<bool> HasOpenLoanAsync(Guid tenantId, Guid memberId, CancellationToken cancellationToken) =>
        unitOfWork.LoanApplicationRepository.AnyAsync(
            loan => loan.TenantId == tenantId && loan.MemberId == memberId
                && (loan.Status == LoanStatus.Approved || loan.Status == LoanStatus.DisbursementPending
                    || loan.Status == LoanStatus.Disbursed || loan.Status == LoanStatus.Active
                    || loan.Status == LoanStatus.Arrears || loan.Status == LoanStatus.Defaulted),
            cancellationToken);
}
