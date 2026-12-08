using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.Banking.Ledger;

public sealed class BankingLedgerSubjectItems(IBankingUnitOfWork unitOfWork, ICurrentTenantProvider tenantProvider) : ILedgerSubjectItems
{
    public async Task<IReadOnlyList<LedgerSubjectItem>> ListAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        var savings = await unitOfWork.SavingsProductRepository
            .ListAsync(q => q.Where(p => p.TenantId == tenantId).Select(p => new { p.Id, p.Code, p.Name }), cancellationToken)
            .ConfigureAwait(false);

        var shares = await unitOfWork.ShareProductRepository
            .ListAsync(q => q.Where(p => p.TenantId == tenantId).Select(p => new { p.Id, p.Code, p.Name }), cancellationToken)
            .ConfigureAwait(false);

        var deposits = await unitOfWork.DepositProductRepository
            .ListAsync(q => q.Where(p => p.TenantId == tenantId).Select(p => new { p.Id, p.Code, p.Name }), cancellationToken)
            .ConfigureAwait(false);

        return
        [
            .. savings.Select(p => new LedgerSubjectItem(BankingLedgerSubjects.SavingsProduct, p.Id, $"{p.Code} - {p.Name}")),
            .. shares.Select(p => new LedgerSubjectItem(BankingLedgerSubjects.ShareProduct, p.Id, $"{p.Code} - {p.Name}")),
            .. deposits.Select(p => new LedgerSubjectItem(BankingLedgerSubjects.DepositProduct, p.Id, $"{p.Code} - {p.Name}"))
        ];
    }
}
