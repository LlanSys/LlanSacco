using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Ledger.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Ledger.Queries;

/// <summary>What <c>PostPastTransactionsCommand</c> would post.</summary>
public sealed record GetPastTransactionsQuery(DateTimeOffset From) : IRequest<AppResponse<List<PastTransactionsResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "It compares current transactions with the current ledger.";
}

internal sealed class GetPastTransactionsQueryHandler(PastTransactions pastTransactions, ICurrentTenantProvider tenantProvider)
    : IRequestHandler<GetPastTransactionsQuery, AppResponse<List<PastTransactionsResponse>>>
{
    public async Task<AppResponse<List<PastTransactionsResponse>>> Handle(GetPastTransactionsQuery query, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<List<PastTransactionsResponse>>(AppError.Forbidden("A tenant is required."));
        }

        var missing = await pastTransactions.FindAsync(tenantId, query.From, cancellationToken).ConfigureAwait(false);

        return AppResponses.Success(missing
            .GroupBy(t => t.Kind)
            .Select(g => new PastTransactionsResponse(
                g.Key,
                g.Count(),
                g.Sum(t => t.Amount),
                g.Min(t => t.Journal.OccurredAt),
                g.Max(t => t.Journal.OccurredAt)))
            .ToList());
    }
}
