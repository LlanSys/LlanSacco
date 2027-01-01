using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.Loans.LoanProducts;

/// <summary>The loan principal members still owe, and the interest charged to them and not paid.</summary>
public sealed class LoanSubledgerBalances(ILoansUnitOfWork unitOfWork, ICurrentTenantProvider tenantProvider) : ISubledgerBalances
{
    public async Task<IReadOnlyList<SubledgerBalance>> GetAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var notPaidOut = LoanStatuses.NotPaidOut;
        var products = await unitOfWork.LoanProductRepository.ListAsync(
            q => q.Where(product => product.TenantId == tenantId).Select(product => new { product.Id, product.ProductName }),
            cancellationToken)
            .ConfigureAwait(false);

        var owed = (await unitOfWork.LoanApplicationRepository.ListAsync(
            q => q.Where(loan => loan.TenantId == tenantId && !notPaidOut.Contains(loan.Status))
                .GroupBy(loan => loan.LoanProductId)
                .Select(group => new { Id = group.Key, Principal = group.Sum(loan => loan.OutstandingPrincipal), Interest = group.Sum(loan => loan.OutstandingInterest) }),
            cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(total => total.Id);

        return
        [
            .. products.Select(product => new SubledgerBalance(
                LoanLedgerSubjects.LoanProduct,
                product.Id,
                LoanProductLedgerSetup.PrincipalAccount(product.ProductName),
                product.ProductName,
                owed.GetValueOrDefault(product.Id)?.Principal ?? 0)),
            .. products.Select(product => new SubledgerBalance(
                LoanLedgerSubjects.InterestReceivable,
                Guid.Empty,
                LoanStartingAccounts.InterestReceivable,
                product.ProductName,
                owed.GetValueOrDefault(product.Id)?.Interest ?? 0))
        ];
    }
}
