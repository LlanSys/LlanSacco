using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.Loans.LoanProducts;

/// <summary>
/// Links each loan product to the account holding what members owe on it and to loan interest income. Finance can change
/// the link on the GL mappings page.
/// </summary>
public sealed class LoanProductLedgerSetup(
    ILoansUnitOfWork unitOfWork,
    ILedgerAccountLinks ledgerAccountLinks,
    ICurrentTenantProvider tenantProvider) : IWorkspaceSetup
{
    public async Task EnsureAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var products = await unitOfWork.LoanProductRepository
            .ListAsync(q => q.Where(product => product.TenantId == tenantId).Select(product => new { product.Id, product.ProductName }), cancellationToken)
            .ConfigureAwait(false);

        await ledgerAccountLinks.AddMissingAsync(
            [
                .. products.Select(product => new LedgerAccountLink(
                    LedgerAccountSubjects.LoanProduct,
                    product.Id,
                    PrincipalAccount(product.ProductName),
                    LoanStartingAccounts.InterestIncome,
                    "Standard loan accounts"))
            ],
            cancellationToken)
            .ConfigureAwait(false);
    }

    internal static string PrincipalAccount(string productName)
    {
        ArgumentNullException.ThrowIfNull(productName);

        if (Has("emergency"))
        {
            return LoanStartingAccounts.EmergencyLoans;
        }

        if (Has("school"))
        {
            return LoanStartingAccounts.SchoolFeeLoans;
        }

        return Has("asset") ? LoanStartingAccounts.AssetFinanceLoans : LoanStartingAccounts.NormalLoans;

        bool Has(string word) => productName.Contains(word, StringComparison.OrdinalIgnoreCase);
    }
}
