using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Common;

namespace LS.Application.Features.Accounting.Services;

public sealed class LedgerAccountLinks(
    IAccountingUnitOfWork unitOfWork,
    LedgerSubjectCatalog catalog,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider) : ILedgerAccountLinks
{
    public async Task AddMissingAsync(IReadOnlyCollection<LedgerAccountLink> links, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(links);

        var tenantId = tenantProvider.TenantId;
        var ids = links.Select(link => link.SubjectId).ToArray();
        var linked = await unitOfWork.LedgerAccountMappingRepository
            .ListAsync(
                q => q.Where(mapping => mapping.TenantId == tenantId && ids.Contains(mapping.SubjectId))
                    .Select(mapping => new { mapping.Subject, mapping.SubjectId }),
                cancellationToken)
            .ConfigureAwait(false);

        var missing = links.Where(link => !linked.Contains(new { link.Subject, link.SubjectId })).ToArray();

        if (missing.Length == 0)
        {
            return;
        }

        var accounts = (await unitOfWork.AccountRepository
            .ListAsync(q => q.Where(account => account.TenantId == tenantId && account.IsActive), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(account => account.AccountCode, StringComparer.Ordinal);

        foreach (var link in missing)
        {
            var subject = catalog.Get(link.Subject);
            var control = Find(link.ControlAccountCode, subject.ControlType);
            var interest = Find(link.InterestAccountCode, subject.InterestType);

            if (control is null || (link.InterestAccountCode is not null && interest is null))
            {
                continue;
            }

            await unitOfWork.LedgerAccountMappingRepository.CreateAsync(
                new LedgerAccountMapping
                {
                    TenantId = tenantId,
                    Subject = link.Subject,
                    SubjectId = link.SubjectId,
                    ControlGlAccountId = control.Id,
                    InterestGlAccountId = interest?.Id,
                    Description = link.Description,
                    CreatedBy = actorProvider.ActorId
                },
                cancellationToken)
                .ConfigureAwait(false);
        }

        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        Account? Find(string? code, AccountType? type) =>
            code is not null && accounts.TryGetValue(code, out var account) && account.AccountType == type ? account : null;
    }
}
