using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.FOSA.Enums;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Reversals.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Reversals.Queries;

/// <summary>The tills open now, for whoever approves the reversal of cash at the counter.</summary>
public sealed record GetReversalTillsQuery : IRequest<AppResponse<List<ReversalTillResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Cash balances must be current.";
}

internal sealed class GetReversalTillsQueryHandler(IBankingUnitOfWork unitOfWork)
    : IRequestHandler<GetReversalTillsQuery, AppResponse<List<ReversalTillResponse>>>
{
    public async Task<AppResponse<List<ReversalTillResponse>>> Handle(GetReversalTillsQuery query, CancellationToken cancellationToken) =>
        AppResponses.Success(await unitOfWork.TellerTillRepository
            .ListAsync(
                q => q.Where(t => t.Status == TillStatus.Open)
                    .OrderBy(t => t.TillName)
                    .Select(t => new ReversalTillResponse(t.Id, t.TillName, t.CurrentBalance)),
                cancellationToken)
            .ConfigureAwait(false));
}
