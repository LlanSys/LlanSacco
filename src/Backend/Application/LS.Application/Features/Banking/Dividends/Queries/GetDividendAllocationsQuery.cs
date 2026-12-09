using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Dividends.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Dividends.Queries;

public sealed record GetDividendAllocationsQuery(Guid RunId) : IRequest<AppResponse<List<DividendAllocationResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Dividend amounts and payment status must be current.";
}

internal sealed class GetDividendAllocationsQueryHandler(IBankingUnitOfWork unitOfWork, IMemberDirectory members)
    : IRequestHandler<GetDividendAllocationsQuery, AppResponse<List<DividendAllocationResponse>>>
{
    public async Task<AppResponse<List<DividendAllocationResponse>>> Handle(
        GetDividendAllocationsQuery query,
        CancellationToken cancellationToken)
    {
        var allocations = await unitOfWork.DividendAllocationRepository
            .ListAsync(q => q.Where(a => a.DividendRunId == query.RunId), cancellationToken)
            .ConfigureAwait(false);

        var names = await members
            .GetDisplayNamesAsync(allocations.Select(a => a.MemberId).Distinct().ToArray(), cancellationToken)
            .ConfigureAwait(false);

        return AppResponses.Success(allocations
            .Select(a => new DividendAllocationResponse(
                names.TryGetValue(a.MemberId, out var name) ? name : "Unknown member",
                a.AverageShares,
                a.Dividend,
                a.WithholdingTax,
                a.Dividend - a.WithholdingTax,
                a.PaidAt is not null))
            .OrderBy(a => a.MemberName, StringComparer.CurrentCultureIgnoreCase)
            .ToList());
    }
}
