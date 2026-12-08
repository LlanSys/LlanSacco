using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Savings.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Savings.Queries;

public sealed record GetSavingsInterestAllocationsQuery(Guid RunId) : IRequest<AppResponse<List<SavingsInterestAllocationResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Interest amounts and payment status must be current.";
}

internal sealed class GetSavingsInterestAllocationsQueryHandler(IBankingUnitOfWork unitOfWork, IMemberDirectory members)
    : IRequestHandler<GetSavingsInterestAllocationsQuery, AppResponse<List<SavingsInterestAllocationResponse>>>
{
    public async Task<AppResponse<List<SavingsInterestAllocationResponse>>> Handle(
        GetSavingsInterestAllocationsQuery query,
        CancellationToken cancellationToken)
    {
        var allocations = await unitOfWork.SavingsInterestAllocationRepository
            .ListAsync(q => q.Where(a => a.SavingsInterestRunId == query.RunId), cancellationToken)
            .ConfigureAwait(false);

        var names = await members
            .GetDisplayNamesAsync(allocations.Select(a => a.MemberId).Distinct().ToArray(), cancellationToken)
            .ConfigureAwait(false);

        return AppResponses.Success(allocations
            .Select(a => new SavingsInterestAllocationResponse(
                names.TryGetValue(a.MemberId, out var name) ? name : "Unknown member",
                a.AverageBalance,
                a.Interest,
                a.WithholdingTax,
                a.Interest - a.WithholdingTax,
                a.PaidAt is not null))
            .OrderBy(a => a.MemberName, StringComparer.CurrentCultureIgnoreCase)
            .ToList());
    }
}
