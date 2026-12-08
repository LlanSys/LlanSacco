using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.Services;
using LS.Application.Utilities;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Queries;

/// <summary>Compares each control account with the records behind it.</summary>
public sealed record GetBalanceCheckQuery : IRequest<AppResponse<BalanceCheckResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "The check must compare balances as they are now.";
}

internal sealed class GetBalanceCheckQueryHandler(
    IAccountingUnitOfWork unitOfWork,
    IEnumerable<ISubledgerBalances> sources,
    LedgerSubjectCatalog catalog,
    TimeProvider clock) : IRequestHandler<GetBalanceCheckQuery, AppResponse<BalanceCheckResponse>>
{
    public async Task<AppResponse<BalanceCheckResponse>> Handle(GetBalanceCheckQuery request, CancellationToken cancellationToken)
    {
        var accounts = await unitOfWork.AccountRepository.ListAsync(q => q, cancellationToken).ConfigureAwait(false);
        var byId = accounts.ToDictionary(account => account.Id);
        var byCode = accounts.ToDictionary(account => account.AccountCode, StringComparer.Ordinal);

        var mapped = (await unitOfWork.LedgerAccountMappingRepository.ListAsync(q => q, cancellationToken).ConfigureAwait(false))
            .ToDictionary(mapping => (mapping.Subject, mapping.SubjectId), mapping => mapping.ControlGlAccountId);

        var balances = new List<SubledgerBalance>();

        foreach (var source in sources)
        {
            balances.AddRange(await source.GetAsync(cancellationToken).ConfigureAwait(false));
        }

        // Read last, so that "now" covers everything the records above could already include.
        var now = clock.GetUtcNow();
        var ledger = await unitOfWork.AccountRepository.GetAccountBalancesAsync(now, cancellationToken).ConfigureAwait(false);
        var failedPostings = await unitOfWork.AccountingIntegrationErrorRepository
            .CountAsync(error => error.Status != AccountingIntegrationStatuses.Resolved, cancellationToken)
            .ConfigureAwait(false);

        var rows = balances
            .GroupBy(balance => Find(balance) is { } account ? account.AccountCode : balance.StandardAccountCode)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => Row(group.Key, [.. group]))
            .Where(row => row.RecordsBalance != 0 || row.LedgerBalance != 0)
            .ToList();

        return AppResponses.Success(new BalanceCheckResponse(now, failedPostings, rows));

        Account? Find(SubledgerBalance balance) =>
            mapped.TryGetValue((balance.Subject, balance.SubjectId), out var id)
                ? byId.GetValueOrDefault(id)
                : byCode.GetValueOrDefault(balance.StandardAccountCode);

        BalanceCheckRowResponse Row(string code, SubledgerBalance[] parts)
        {
            var account = byCode.GetValueOrDefault(code);
            var type = account?.AccountType ?? catalog.Get(parts[0].Subject).ControlType;
            var net = account is null ? 0 : ledger.GetValueOrDefault(account.Id);

            return new BalanceCheckRowResponse(
                code,
                account?.AccountName ?? "Missing from the chart of accounts",
                parts.Sum(part => part.Amount),
                type is AccountType.Asset or AccountType.Expense ? net : -net,
                [.. parts.Where(part => part.Amount != 0).Select(part => new BalanceCheckPartResponse(part.Name, part.Amount))]);
        }
    }
}
