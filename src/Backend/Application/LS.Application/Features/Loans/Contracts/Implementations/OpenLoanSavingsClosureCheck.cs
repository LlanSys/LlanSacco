using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Application.Features.Loans.Contracts.Interfaces;

namespace LS.Application.Features.Loans.Contracts.Implementations;

/// <summary>A member who still owes on a loan, or has one about to be paid out, keeps their savings account open.</summary>
internal sealed class OpenLoanSavingsClosureCheck(ILoanOwnershipQueries loans) : ISavingsClosureCheck
{
    public async Task<string?> FindBlockerAsync(Guid tenantId, Guid memberId, CancellationToken cancellationToken)
    {
        if (await loans.HasOpenLoanAsync(tenantId, memberId, cancellationToken).ConfigureAwait(false))
        {
            return "The member has a loan that is not fully repaid.";
        }

        return null;
    }
}
