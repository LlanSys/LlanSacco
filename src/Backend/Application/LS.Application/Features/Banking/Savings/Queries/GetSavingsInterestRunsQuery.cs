using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Savings.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Savings.Queries;

public sealed record GetSavingsInterestRunsQuery : IRequest<AppResponse<List<SavingsInterestRunResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Interest approval and payment status must be current.";
}

internal sealed class GetSavingsInterestRunsQueryHandler(IBankingUnitOfWork unitOfWork)
    : IRequestHandler<GetSavingsInterestRunsQuery, AppResponse<List<SavingsInterestRunResponse>>>
{
    public async Task<AppResponse<List<SavingsInterestRunResponse>>> Handle(
        GetSavingsInterestRunsQuery query,
        CancellationToken cancellationToken)
    {
        var runs = await unitOfWork.SavingsInterestRunRepository
            .ListAsync(q => q.OrderByDescending(r => r.Year).ThenByDescending(r => r.CreatedAt), cancellationToken)
            .ConfigureAwait(false);

        var products = await unitOfWork.SavingsProductRepository.ListAsync(q => q.OrderBy(p => p.Name), cancellationToken).ConfigureAwait(false);
        var names = products.ToDictionary(p => p.Id, p => p.Name);

        return AppResponses.Success(runs.Select(r => new SavingsInterestRunResponse(
            r.Id,
            names.GetValueOrDefault(r.SavingsProductId, "Unknown product"),
            r.Year,
            r.Rate,
            r.WithholdingTaxRate,
            r.Status.ToString(),
            r.AccountCount,
            r.TotalInterest,
            r.TotalTax,
            r.TotalInterest - r.TotalTax,
            r.ApprovalReference))
            .ToList());
    }
}
