using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.CheckOff.Ledger;

/// <summary>What employers owe for posted deductions that were not reversed, less what they have paid.</summary>
public sealed class CheckOffSubledgerBalances(ICheckOffUnitOfWork unitOfWork, ICurrentTenantProvider tenantProvider) : ISubledgerBalances
{
    public async Task<IReadOnlyList<SubledgerBalance>> GetAsync(CancellationToken cancellationToken)
    {
        var owed = await EmployerBalances.GetAsync(unitOfWork, tenantProvider.TenantId, null, cancellationToken).ConfigureAwait(false);

        return
        [
            new SubledgerBalance(
                CheckOffLedgerSubjects.EmployerReceivable,
                Guid.Empty,
                CheckOffStartingAccounts.EmployerReceivable,
                "Owed by employers",
                owed.Values.Sum())
        ];
    }
}
