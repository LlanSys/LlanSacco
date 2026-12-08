using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.Loans.LoanProducts;

public sealed class LoanLedgerSubjectItems(ILoansUnitOfWork unitOfWork, ICurrentTenantProvider tenantProvider) : ILedgerSubjectItems
{
    public async Task<IReadOnlyList<LedgerSubjectItem>> ListAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var products = await unitOfWork.LoanProductRepository
            .ListAsync(q => q.Where(p => p.TenantId == tenantId).Select(p => new { p.Id, p.ProductCode, p.ProductName }), cancellationToken)
            .ConfigureAwait(false);

        return [.. products.Select(p => new LedgerSubjectItem(LoanLedgerSubjects.LoanProduct, p.Id, $"{p.ProductCode} - {p.ProductName}"))];
    }
}
