using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.Accounting.Services;

/// <summary>
/// Gives a workspace with no accounts the standard chart and a default payment channel. It adds no balances. A workspace
/// that already has accounts only receives the interest payable account, which was added to the standard chart later.
/// </summary>
public sealed class ChartOfAccountsSetup(
    IAccountingUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider) : IWorkspaceSetup
{
    public async Task EnsureAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (await unitOfWork.AccountRepository.AnyAsync(account => account.TenantId == tenantId, cancellationToken).ConfigureAwait(false))
        {
            await AddInterestPayableAsync(tenantId, cancellationToken).ConfigureAwait(false);
            return;
        }

        var actor = actorProvider.ActorId;
        var accounts = StandardChartOfAccounts.Accounts.ToDictionary(
            account => account.Code,
            account => Account.Create(tenantId, account.Code, account.Name, account.Type, account.Description, actor),
            StringComparer.Ordinal);

        foreach (var account in accounts.Values)
        {
            await unitOfWork.AccountRepository.CreateAsync(account, cancellationToken).ConfigureAwait(false);
        }

        // Everything commits together, so a failure leaves no partial chart and the next run starts again.
        await unitOfWork.LedgerAccountMappingRepository.CreateAsync(
            new LedgerAccountMapping
            {
                TenantId = tenantId,
                Subject = LedgerAccountSubjects.DefaultPaymentChannel,
                SubjectId = Guid.Empty,
                ControlGlAccountId = accounts[StandardChartOfAccounts.Bank].Id,
                Description = "Standard bank account",
                CreatedBy = actor
            },
            cancellationToken)
            .ConfigureAwait(false);

        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task AddInterestPayableAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        if (await unitOfWork.AccountRepository
            .AnyAsync(a => a.TenantId == tenantId && a.AccountCode == StandardChartOfAccounts.InterestPayable, cancellationToken)
            .ConfigureAwait(false))
        {
            return;
        }

        var standard = StandardChartOfAccounts.Accounts.Single(a => a.Code == StandardChartOfAccounts.InterestPayable);
        await unitOfWork.AccountRepository.CreateAsync(
            Account.Create(tenantId, standard.Code, standard.Name, standard.Type, standard.Description, actorProvider.ActorId),
            cancellationToken)
            .ConfigureAwait(false);

        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
    }
}
