using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.Accounting.Services;

/// <summary>
/// Gives a workspace with no accounts the standard chart, the accounts each feature needs and a default payment channel. It
/// adds no balances. A workspace that already has accounts only receives those that were added later.
/// </summary>
public sealed class ChartOfAccountsSetup(
    IAccountingUnitOfWork unitOfWork,
    IEnumerable<IStartingAccounts> features,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider) : IWorkspaceSetup
{
    private readonly StandardAccount[] _chart = [.. StandardChartOfAccounts.Accounts, .. features.SelectMany(feature => feature.Accounts)];

    public async Task EnsureAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (await unitOfWork.AccountRepository.AnyAsync(account => account.TenantId == tenantId, cancellationToken).ConfigureAwait(false))
        {
            await AddLaterAccountsAsync(tenantId, cancellationToken).ConfigureAwait(false);
            return;
        }

        var actor = actorProvider.ActorId;
        var accounts = _chart.ToDictionary(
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

    private async Task AddLaterAccountsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var added = false;

        foreach (var standard in _chart.Where(account => account.IsAddedLater))
        {
            if (await unitOfWork.AccountRepository
                .AnyAsync(a => a.TenantId == tenantId && a.AccountCode == standard.Code, cancellationToken)
                .ConfigureAwait(false))
            {
                continue;
            }

            await unitOfWork.AccountRepository.CreateAsync(
                Account.Create(tenantId, standard.Code, standard.Name, standard.Type, standard.Description, actorProvider.ActorId),
                cancellationToken)
                .ConfigureAwait(false);

            added = true;
        }

        if (added)
        {
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
