using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;

namespace LS.Application.Features.Loans.LoanAccounts;

/// <summary>Loan interest is dated the day it falls due, so all of a year's interest is charged before the year is locked.</summary>
public sealed class LoanInterestLockCheck(ILoansUnitOfWork unitOfWork, ICurrentTenantProvider tenantProvider) : ILedgerLockCheck
{
    public async Task<IReadOnlyList<LedgerLockProblem>> FindProblemsAsync(FinancialYear year, CancellationToken cancellationToken)
    {
        var uncharged = await LoanAccountReader
            .ListUnchargedAsync(unitOfWork, tenantProvider.TenantId, year.End, cancellationToken)
            .ConfigureAwait(false);

        return uncharged.Count == 0
            ? []
            :
            [
                new LedgerLockProblem(
                    $"Loans with interest due by {year.End:d MMMM yyyy} that is not charged yet: {uncharged.Count}. It is charged every night.",
                    Blocks: true)
            ];
    }
}
