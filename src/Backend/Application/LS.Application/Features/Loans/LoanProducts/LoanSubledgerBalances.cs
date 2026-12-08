using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Enums;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.Loans.LoanProducts;

/// <summary>The loan principal members still owe. Loan interest reaches the ledger only when it is paid.</summary>
public sealed class LoanSubledgerBalances(ILoansUnitOfWork unitOfWork, ICurrentTenantProvider tenantProvider) : ISubledgerBalances
{
    // Every other loan counts, so one with an unexpected status shows up instead of being missed.
    private static readonly LoanStatus[] NotPaidOut =
    [
        LoanStatus.Draft, LoanStatus.Submitted, LoanStatus.UnderReview, LoanStatus.Approved, LoanStatus.Rejected,
        LoanStatus.DisbursementPending, LoanStatus.Cancelled
    ];

    public async Task<IReadOnlyList<SubledgerBalance>> GetAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var products = await unitOfWork.LoanProductRepository.ListAsync(
            q => q.Where(product => product.TenantId == tenantId).Select(product => new { product.Id, product.ProductName }),
            cancellationToken)
            .ConfigureAwait(false);

        var owed = (await unitOfWork.LoanApplicationRepository.ListAsync(
            q => q.Where(loan => loan.TenantId == tenantId && !NotPaidOut.Contains(loan.Status))
                .GroupBy(loan => loan.LoanProductId)
                .Select(group => new { Id = group.Key, Total = group.Sum(loan => loan.OutstandingPrincipal) }),
            cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(total => total.Id, total => total.Total);

        return
        [
            .. products.Select(product => new SubledgerBalance(
                LedgerAccountSubjects.LoanProduct,
                product.Id,
                LoanProductLedgerSetup.PrincipalAccount(product.ProductName),
                product.ProductName,
                owed.GetValueOrDefault(product.Id)))
        ];
    }
}
