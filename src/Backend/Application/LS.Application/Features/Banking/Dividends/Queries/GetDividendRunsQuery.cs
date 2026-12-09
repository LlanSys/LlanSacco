using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Dividends.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Dividends.Queries;

public sealed record GetDividendRunsQuery : IRequest<AppResponse<List<DividendRunResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Dividend approval and payment status must be current.";
}

internal sealed class GetDividendRunsQueryHandler(IBankingUnitOfWork unitOfWork)
    : IRequestHandler<GetDividendRunsQuery, AppResponse<List<DividendRunResponse>>>
{
    public async Task<AppResponse<List<DividendRunResponse>>> Handle(
        GetDividendRunsQuery query,
        CancellationToken cancellationToken)
    {
        var runs = await unitOfWork.DividendRunRepository
            .ListAsync(q => q.OrderByDescending(r => r.Year).ThenByDescending(r => r.CreatedAt), cancellationToken)
            .ConfigureAwait(false);

        var products = await unitOfWork.SavingsProductRepository.ListAsync(q => q.OrderBy(p => p.Name), cancellationToken).ConfigureAwait(false);
        var names = products.ToDictionary(p => p.Id, p => p.Name);

        return AppResponses.Success(runs.Select(r => new DividendRunResponse(
            r.Id,
            names.GetValueOrDefault(r.SavingsProductId, "Unknown product"),
            r.Year,
            r.Rate,
            r.WithholdingTaxRate,
            r.Status.ToString(),
            r.MemberCount,
            r.TotalDividend,
            r.TotalTax,
            r.TotalDividend - r.TotalTax,
            r.ApprovalReference))
            .ToList());
    }
}
