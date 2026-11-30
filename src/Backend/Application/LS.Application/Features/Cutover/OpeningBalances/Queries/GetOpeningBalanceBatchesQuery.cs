using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Cutover.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Cutover.Dtos;
using MediatR;

namespace LS.Application.Features.Cutover.OpeningBalances.Queries;

public sealed record GetOpeningBalanceBatchesQuery : IRequest<AppResponse<IReadOnlyList<OpeningBalanceBatchResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Cutover batches change status during the dry run, approval and posting.";
}

internal sealed class GetOpeningBalanceBatchesQueryHandler(ICutoverUnitOfWork unitOfWork)
    : IRequestHandler<GetOpeningBalanceBatchesQuery, AppResponse<IReadOnlyList<OpeningBalanceBatchResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<OpeningBalanceBatchResponse>>> Handle(GetOpeningBalanceBatchesQuery request, CancellationToken cancellationToken)
    {
        var batches = await unitOfWork.OpeningBalanceBatchRepository
            .ListAsync(q => q.OrderByDescending(b => b.CreatedAt), cancellationToken).ConfigureAwait(false);
        return AppResponses.Success<IReadOnlyList<OpeningBalanceBatchResponse>>(batches.Select(OpeningBalanceBatchMapping.ToResponse).ToList());
    }
}
